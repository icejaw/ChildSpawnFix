using BepInEx;
using BepInEx.Configuration;
using EntityStates.ChildMonster;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChildSpawnFix;

[BepInPlugin(PluginGuid, nameof(ChildSpawnFix), PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string PluginGuid = "com.icejaw.childspawnfix";
    public const string PluginVersion = "1.0.0";
    private Harmony? harmony;
    private static ConfigEntry<bool>? fixEnabled;

    private void Awake()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

        fixEnabled = Config.Bind("General", "Enabled", true, "Give the Child a short lead-in before the original fade-in.");
        harmony = Harmony.CreateAndPatchAll(typeof(SpawnPatch), PluginGuid);
        Logger.LogInfo($"ChildSpawnFix {PluginVersion} loaded.");
    }

    private void OnDestroy() => harmony?.UnpatchSelf();

    [HarmonyPatch(typeof(SpawnState), nameof(SpawnState.OnEnter))]
    private static class SpawnPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SpawnState __instance)
        {
            if (fixEnabled?.Value == false) return;

            var machine = __instance.outer;
            if (!machine) return;
            var locator = machine.commonComponents.modelLocator;
            if (!locator) return;
            var model = locator.modelTransform;
            if (!model || !model.TryGetComponent<PrintController>(out var print)) return;

            // Only retime the stock back-to-front sweep. The pose moves through
            // the cutoff, so delaying the entire sweep would hide the Child twice.
            if (print.startingPrintHeight != 4f || print.maxPrintHeight != -1f || print.printTime <= .8f) return;

            // The extra 0.62 units move first contact from ~0.13 to ~0.33 s.
            // At 0.8 s match both the height and speed of the 0.1.3 smoothstep.
            const float start = 2.10f;
            const float previousStart = 1.48f;
            float join = .8f / print.printTime;
            float scale = (previousStart - print.maxPrintHeight) / (start - print.maxPrintHeight);
            float value = 1f - scale * (1f - join * join * (3f - 2f * join));
            float slope = scale * 6f * join * (1f - join);
            print.startingPrintHeight = start;
            print.printCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(join, value, slope, slope),
                new Keyframe(1f, 1f, 0f, 0f));
        }
    }
}
