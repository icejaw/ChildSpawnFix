using Mono.Cecil;
using Mono.Cecil.Cil;

// Check the compiled patch and the game's side of the contract without booting Unity.
using var plugin = ModuleDefinition.ReadModule(args[0]);
using var game = ModuleDefinition.ReadModule(Path.Combine(args[1], "RoR2.dll"));
var spawn = game.GetType("EntityStates.ChildMonster.SpawnState");
var print = game.GetType("RoR2.PrintController");
var enter = spawn.Methods.Single(m => m.Name == "OnEnter");
var patch = plugin.GetTypes().Single(t => t.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyPatch"));
var target = patch.CustomAttributes.Single(a => a.AttributeType.Name == "HarmonyPatch").ConstructorArguments;
var postfix = patch.Methods.Single(m => m.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyPostfix"));
var instance = postfix.Parameters.Single();

void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
    Console.WriteLine($"PASS {description}");
}

var registration = plugin.GetType("ChildSpawnFix.Plugin").CustomAttributes.Single(a =>
    a.AttributeType.FullName == "BepInEx.BepInPlugin");
Check((string)registration.ConstructorArguments[0].Value == "com.icejaw.childspawnfix" &&
      (string)registration.ConstructorArguments[2].Value == ChildSpawnFix.Plugin.PluginVersion &&
      plugin.Assembly.Name.Version.ToString(3) == ChildSpawnFix.Plugin.PluginVersion,
      "Compiled DLL has the expected BepInEx ID and release version");

Check(((TypeReference)target[0].Value).FullName == spawn.FullName && (string)target[1].Value == enter.Name &&
      postfix.IsStatic && instance.Name == "__instance" && instance.ParameterType.FullName == spawn.FullName,
      "Postfix targets Child spawn entry and takes the spawning instance");

static IEnumerable<Instruction> Calls(MethodDefinition method, string type, string name) =>
    method.Body.Instructions.Where(i => i.Operand is MethodReference m &&
        m.DeclaringType.FullName == type && m.Name == name);

static bool LooksUpPrint(MethodDefinition method, string owner, string name) =>
    Calls(method, owner, name).Any(i => i.Operand is GenericInstanceMethod m &&
        m.GenericArguments.Single().FullName == "RoR2.PrintController");

Check(LooksUpPrint(enter, "UnityEngine.GameObject", "GetComponent") &&
      Calls(enter, "UnityEngine.Behaviour", "set_enabled").Last().Previous.OpCode == OpCodes.Ldc_I4_1,
      "Installed game enables the print controller on spawn");
var writes = postfix.Body.Instructions.Where(i => i.OpCode == OpCodes.Stfld || i.OpCode == OpCodes.Stsfld);
Check(LooksUpPrint(postfix, "UnityEngine.Component", "TryGetComponent") &&
      !Calls(postfix, "UnityEngine.Behaviour", "set_enabled").Any() &&
      writes.All(i => i.Operand is FieldReference f && f.DeclaringType.FullName == print.FullName) &&
      writes.Select(i => ((FieldReference)i.Operand).Name).Order().SequenceEqual(new[] { "printCurve", "startingPrintHeight" }),
      "Only the starting slice and fade curve change, leaving the controller enabled");

bool UsesField(MethodDefinition method, string name, OpCode op) =>
    method.Body.Instructions.Any(i => i.OpCode == op && i.Operand is FieldReference f &&
        f.Name == name && f.DeclaringType.FullName == print.FullName);

var threshold = print.Methods.Single(m => m.Name == "SetPrintThreshold");
var update = print.Methods.Single(m => m.Name == "UpdatePrint");
var skin = print.Methods.Single(m => m.Name == "OnSkinApplied");
Check(UsesField(threshold, "startingPrintHeight", OpCodes.Ldfld) &&
      UsesField(threshold, "maxPrintHeight", OpCodes.Ldfld) &&
      Calls(update, "UnityEngine.AnimationCurve", "Evaluate").Any() &&
      Calls(update, print.FullName, "SetPrintThreshold").Any(),
      "The game animates between the two slices using its own curve");
Check(!UsesField(skin, "startingPrintHeight", OpCodes.Stfld) &&
      Calls(skin, print.FullName, "SetPrintThreshold").Any(),
      "Skin application uses the adjusted start without overwriting it");

Simulation.RunChecks(Check);
