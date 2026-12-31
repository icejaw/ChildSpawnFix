using System.Reflection;
using BepInEx.Bootstrap;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using Helper = ChildSpawnTest.Plugin;

static class Simulation
{
    public static void RunChecks(Action<bool, string> check)
    {
        const BindingFlags hidden = BindingFlags.NonPublic;
        var helper = new Helper();
        void Call(string method) => typeof(Helper).GetMethod(method, hidden | BindingFlags.Instance)!.Invoke(helper, null);
        var allow = typeof(Helper).GetNestedType("SummonFilter", hidden)!.GetMethod("Prefix", hidden | BindingFlags.Static)!
            .CreateDelegate<Func<MasterSummon, bool>>();
        var monster = new MasterSummon { teamIndexOverride = TeamIndex.Monster };
        var director = CombatDirector.cvDirectorCombatDisable;
        Call("Awake");
        void Begin() => Run.onRunStartGlobal!(Run.instance = new Run());
        void End() => Run.onRunDestroyGlobal!(Run.instance);

        var enemy = new TeamComponent(TeamIndex.Monster);
        Input.pressed = KeyCode.F10;
        NetworkServer.active = false;
        Begin();
        Call("Update");
        check(!director.value && allow(monster) && enemy.body.healthComponent.alive, "Remote clients leave the run alone");
        End();
        NetworkServer.active = true;
        Begin();
        Call("Update");
        check(!director.value && allow(monster) && enemy.body.healthComponent.alive, "Hosted multiplayer defaults to unchanged");
        Input.pressed = null;
        End();
        RoR2Application.isInSinglePlayer = true;
        Begin();
        check(!director.value && allow(monster), "Missing expansion leaves normal spawns active");
        End();
        Run.expansion = true;
        Begin();
        check(director.value && !allow(monster), "Solo run blocks monsters");
        director.value = false;
        SceneDirector.onPrePopulateMonstersSceneServer!(new SceneDirector());
        check(director.value, "Suppression restored before scene population");
        foreach (var team in new[] { TeamIndex.Monster, TeamIndex.Lunar, TeamIndex.Void, TeamIndex.EndOfTheCycle })
            check(!allow(new MasterSummon { summonerBodyObject = new GameObject { team = team } }),
                $"Inherited {team} summon blocked");
        check(allow(new MasterSummon { teamIndexOverride = TeamIndex.Player }), "Friendly summons allowed");

        int count = 0;
        MasterSummon? last = null;
        MasterSummon.onPerform = request =>
        {
            count++;
            last = request;
            check(allow(request) && !allow(monster), "Only the specific manual summon passes");
            check(request.masterPrefab == MasterCatalog.child && request.teamIndexOverride == TeamIndex.Monster &&
                request.position.y == 0 && request.position.z > 4, "Real monster requested ahead on ground");
        };
        Call("Update");
        Input.pressed = KeyCode.F8;
        Time.timeScale = 0;
        Call("Update");
        Time.timeScale = 1;
        Physics.blocked = true;
        Call("Update");
        Physics.blocked = false;
        Physics.occupied = true;
        Call("Update");
        Physics.occupied = false;
        check(count == 0, "No spawn without input, while paused, behind cover or in occupied space");
        Call("Update");
        check(count == 1 && !allow(last!), "One spawn per press and no lingering exemption");
        Input.pressed = KeyCode.F9;
        Call("Update");
        check(Chat.last.Contains("Install ChildSpawnFix") && count == 1, "Missing fix gives feedback without spawning");
        End();
        check(!director.value && allow(monster), "Normal director and summons restored");

        var fix = new ChildSpawnFix.Plugin();
        typeof(ChildSpawnFix.Plugin).GetMethod("Awake", hidden | BindingFlags.Instance)!.Invoke(fix, null);
        Chainloader.PluginInfos["com.icejaw.childspawnfix"] = new PluginInfo { Instance = fix };
        Begin();
        var apply = typeof(ChildSpawnFix.Plugin).GetNestedType("SpawnPatch", hidden)!
            .GetMethod("Postfix", hidden | BindingFlags.Static)!.CreateDelegate<Action<EntityStates.ChildMonster.SpawnState>>();
        var state = new EntityStates.ChildMonster.SpawnState();
        var model = state.outer.commonComponents.modelLocator.modelTransform;
        apply(state);
        var print = new PrintController();
        model.component = print;
        apply(state);
        check(print.enabled && print.startingPrintHeight == 2.1f && print.maxPrintHeight == -1f && print.printTime == 3f,
            "Spawn patch tolerates missing controllers and preserves the three-second controller duration");
        float first = print.startingPrintHeight;
        float Height(float seconds) => first + (print.maxPrintHeight - first) * print.printCurve.Evaluate(seconds / print.printTime);
        float PreviousHeight(float seconds)
        {
            float t = seconds / 3f;
            return 1.48f - 2.48f * t*t*(3 - 2*t);
        }

        // Estimated frontmost depths from the stock FrolicEnter pose at 60 Hz.
        bool Visible(float height, float depth) => 5 * (height - depth) <= 1 + 6 * .756f;
        check(!Visible(PreviousHeight(7/60f), .349f) && Visible(PreviousHeight(8/60f), .376f) &&
              !Visible(Height(19/60f), .671f) && Visible(Height(20/60f), .682f),
            "First visible sample shifts by 12 frames at 60 Hz (0.2 seconds)");
        check(Visible(Height(.5f), .718f) && !Visible(Height(.5f), 0) &&
              Visible(Height(.75f), .21f) && Visible(Height(.8f), .20f),
            "The reveal stays partial at first and remains visible as the pose moves back");
        // Reconstruct the 1.0.0 opening from its height and velocity at 0.8 s.
        float join = .8f / 3f;
        var opening = new AnimationCurve(new Keyframe(0f, 2.1f, 0f, 0f),
            new Keyframe(.8f, PreviousHeight(.8f), -2.48f * 2f * join * (1f - join), 0f));
        check(Enumerable.Range(0, 49).All(i => Math.Abs(Height(i/60f) - opening.Evaluate(i/60f)) < 1e-5f),
            "The first 0.8 seconds match the released fade");
        check(Height(1f) > PreviousHeight(.85f) - .005f && Height(1.28f) > PreviousHeight(.90f),
            "The reveal continues through the arms-out pose");
        check(Height(1.39f) > PreviousHeight(.95f) && Height(1.42f) < PreviousHeight(.95f) &&
              Math.Abs(Height(1.50f) - PreviousHeight(1.04f)) < 1e-5f,
            "The visible finish moves about 0.46 seconds later, just before the arms drop");
        check(Height(3f) == -1f, "The original final slice is reached at three seconds");
        check(Enumerable.Range(1,180).All(i => Height(i/60f) < Height((i-1)/60f)),
            "The fade advances continuously");
        float NextStart(float start = 4f, float duration = 3f)
        {
            var next = new EntityStates.ChildMonster.SpawnState();
            var controller = new PrintController { startingPrintHeight = start, printTime = duration };
            next.outer.commonComponents.modelLocator.modelTransform.component = controller;
            apply(next);
            return controller.startingPrintHeight;
        }
        check(NextStart(.95f) == .95f, "Earlier reveal from another mod is left intact");

        check(NextStart(duration: 1.5f) == 4f && NextStart(duration: 4f) == 4f,
            "Nonstandard print durations are left alone");

        Time.timeScale = 0;
        Call("Update");
        Time.timeScale = 1;
        check(NextStart() == first, "Paused game ignores F9");
        Call("Update");
        check(NextStart() == 4 && print.startingPrintHeight == first && Chat.last.Contains("Fix OFF"),
            "F9 leaves the next fade intact and the previous Child unchanged");
        check(count == 1 && director.value && !allow(monster), "Toggling neither spawns nor releases monsters");

        var enemies = new[] { enemy, new TeamComponent(TeamIndex.Monster), new TeamComponent(TeamIndex.Lunar),
            new TeamComponent(TeamIndex.Void), new TeamComponent(TeamIndex.EndOfTheCycle) };
        enemies[1].body.master = null!;
        var ally = new TeamComponent(TeamIndex.Player);
        var neutral = new TeamComponent(TeamIndex.Neutral);
        var player = new TeamComponent(TeamIndex.Monster);
        player.body.isPlayerControlled = true;
        var dead = new TeamComponent(TeamIndex.Monster);
        dead.body.healthComponent.alive = false;
        Input.pressed = KeyCode.F10;
        Time.timeScale = 0;
        Call("Update");
        check(enemies.All(e => e.body.healthComponent.alive), "F10 ignored while paused");
        Time.timeScale = 1;
        Call("Update");
        check(enemies.All(e => !e.body.healthComponent.alive), "F10 clears all enemy teams while death callbacks remove members");
        check(ally.body.healthComponent.alive && neutral.body.healthComponent.alive && player.body.healthComponent.alive,
            "Allies, neutrals and player-controlled bodies survive");
        Call("Update");
        check(count == 1 && director.value && !allow(monster) && NextStart() == 4,
            "Repeated clearing leaves spawning and the selected fade unchanged");
        Input.pressed = KeyCode.F8;
        Call("Update");
        check(count == 2, "F8 still spawns after clearing");
        Input.pressed = KeyCode.F9;
        Call("Update");
        check(NextStart() == first && Chat.last.Contains("Fix ON"), "F9 restores the fix on subsequent spawns");
        Call("Update");
        End();
        check(NextStart() == first, "End of run restores the initial mode");
        director.value = true;
        Begin();
        Call("Update");
        Call("OnDestroy");
        check(director.value && allow(monster) && NextStart() == first, "Unload restores both settings");
    }
}
