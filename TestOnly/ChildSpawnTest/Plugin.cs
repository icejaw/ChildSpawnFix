using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using RoR2;
using RoR2.ExpansionManagement;
using UnityEngine;
using UnityEngine.Networking;

namespace ChildSpawnTest;

[BepInPlugin(PluginGuid, nameof(ChildSpawnTest), PluginVersion)]
[BepInProcess("Risk of Rain 2.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string PluginGuid = "com.icejaw.childspawntest";
    public const string PluginVersion = "0.1.4";
    private ConfigEntry<KeyCode> spawnKey = null!;
    private ConfigEntry<KeyCode> toggleKey = null!;
    private ConfigEntry<KeyCode> killAllKey = null!;
    private ConfigEntry<bool>? fixEnabled;
    private bool initialFixEnabled;
    private ConfigEntry<bool> includeHostedRuns = null!;
    private Harmony? harmony;
    private static Run? testRun;
    private static MasterSummon? requested;
    private bool previousDisable;
    private GameObject child = null!;

    private void Awake()
    {
        if (Application.isBatchMode) return;
        spawnKey = Config.Bind("Test", "SpawnKey", KeyCode.F8, "Spawn one Child on visible ground.");
        toggleKey = Config.Bind("Test", "ToggleFixKey", KeyCode.F9, "Toggle ChildSpawnFix for future spawns.");
        killAllKey = Config.Bind("Test", "KillAllKey", KeyCode.F10, "Kill all living enemies on the stage.");
        includeHostedRuns = Config.Bind("Test", "IncludeHostedRuns", false,
            "Also suppress enemies and allow the host to spawn Children in multiplayer. Affects everyone in the run.");

        harmony = Harmony.CreateAndPatchAll(typeof(SummonFilter), PluginGuid);
        Run.onRunStartGlobal += StartRun;
        Run.onRunDestroyGlobal += EndRun;
        SceneDirector.onPrePopulateMonstersSceneServer += BeforeMonsters;
        Logger.LogInfo($"ChildSpawnTest {PluginVersion} loaded. Spawn key is {spawnKey.Value}. Toggle key is {toggleKey.Value}. Kill all key is {killAllKey.Value}.");
    }

    private void StartRun(Run run)
    {
        if (!NetworkServer.active || !run || testRun == run ||
            (!RoR2Application.isInSinglePlayer && !includeHostedRuns.Value)) return;

        child = MasterCatalog.FindMasterPrefab("ChildMaster");
        if (!child || !child.TryGetComponent<CharacterMaster>(out var master) || !master.bodyPrefab ||
            (master.bodyPrefab.TryGetComponent<ExpansionRequirementComponent>(out var requirement) &&
             requirement.requiredExpansion && !run.IsExpansionEnabled(requirement.requiredExpansion)))
        {
            Logger.LogWarning("Child unavailable. Enable Seekers of the Storm. Normal spawns left unchanged.");
            return;
        }

        // Read the optional plugin's live setting. The helper also works on its own.
        if (Chainloader.PluginInfos.TryGetValue("com.icejaw.childspawnfix", out var fix) && fix.Instance &&
            fix.Instance.Config.TryGetEntry<bool>("General", "Enabled", out var setting))
        {
            fixEnabled = setting;
            initialFixEnabled = setting.Value;
        }

        testRun = run;
        previousDisable = CombatDirector.cvDirectorCombatDisable.value;
        CombatDirector.cvDirectorCombatDisable.SetString("1");
        Logger.LogInfo($"Enemy spawns off. Press {spawnKey.Value} to spawn a Child.");
    }

    private void BeforeMonsters(SceneDirector director)
    {
        if (!Run.instance || !NetworkServer.active) return;
        StartRun(Run.instance);
        if (Active && !CombatDirector.cvDirectorCombatDisable.value)
            CombatDirector.cvDirectorCombatDisable.SetString("1");
    }

    private static bool Active => NetworkServer.active && testRun && testRun == Run.instance;

    private static readonly TeamIndex[] EnemyTeams =
        { TeamIndex.Monster, TeamIndex.Lunar, TeamIndex.Void, TeamIndex.EndOfTheCycle };

    [HarmonyPatch(typeof(MasterSummon), nameof(MasterSummon.Perform))]
    private static class SummonFilter
    {
        [HarmonyPrefix]
        private static bool Prefix(MasterSummon __instance)
        {
            if (!Active || ReferenceEquals(__instance, requested)) return true;
            var team = __instance.teamIndexOverride ?? (__instance.summonerBodyObject
                ? TeamComponent.GetObjectTeam(__instance.summonerBodyObject) : TeamIndex.None);
            return System.Array.IndexOf(EnemyTeams, team) < 0;
        }
    }

    private void KillAllEnemies()
    {
        // Death callbacks can change the live team lists while we clear them.
        var targets = new List<TeamComponent>();
        foreach (var team in EnemyTeams)
            targets.AddRange(TeamComponent.GetTeamMembers(team));

        int cleared = 0;
        foreach (var member in targets)
        {
            if (!member || System.Array.IndexOf(EnemyTeams, member.teamIndex) < 0) continue;
            var body = member.body;
            if (!body || body.isPlayerControlled || !body.healthComponent || !body.healthComponent.alive) continue;
            if (body.master) body.master.TrueKill();
            else body.healthComponent.Suicide(null, null, default(DamageTypeCombo));
            cleared++;
        }
        Logger.LogInfo($"Cleared {cleared} enemies.");
    }

    private void Update()
    {
        if (!Active || Time.timeScale <= 0) return;
        bool spawn = Input.GetKeyDown(spawnKey.Value);
        bool toggle = Input.GetKeyDown(toggleKey.Value);
        bool clear = Input.GetKeyDown(killAllKey.Value);
        if ((!spawn && !toggle && !clear) ||
            Run.instance.isGameOverServer || !Stage.instance || Stage.instance.completed) return;

        var user = LocalUserManager.GetFirstLocalUser();
        if (user == null || !user.cachedBody || !user.cameraRigController || user.isUIFocused) return;
        // Existing bindings take precedence if keys overlap.
        if (clear && !spawn && !toggle)
        {
            KillAllEnemies();
            return;
        }
        if (toggle && toggleKey.Value != spawnKey.Value)
        {
            if (fixEnabled == null)
            {
                Chat.AddMessage("[ChildSpawnTest] Install ChildSpawnFix 0.1.1 or later to toggle the fix.");
                return;
            }

            fixEnabled.Value = !fixEnabled.Value;
            string message = fixEnabled.Value
                ? "Fix ON. New Children fade in after a short delay."
                : "Fix OFF. New Children use the vanilla fade.";
            Chat.AddMessage("[ChildSpawnTest] " + message);
            Logger.LogInfo(message);
            return;
        }

        var camera = user.cameraRigController.sceneCam;
        var player = user.cachedBody.footPosition;
        if (!camera || !Placement.TryFind(camera, player, out var point))
        {
            Chat.AddMessage("[ChildSpawnTest] Aim at open ground a few steps ahead.");
            return;
        }

        // Use the same master and initial body state as a normal monster spawn.
        // Exempt this request only, including when Perform triggers other summons.
        requested = new MasterSummon
        {
            masterPrefab = child,
            position = point,
            rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(player - point, Vector3.up)),
            teamIndexOverride = TeamIndex.Monster
        };
        try
        {
            if (requested.Perform()) Logger.LogInfo($"Spawned Child at {point}.");
            else Chat.AddMessage("[ChildSpawnTest] Spawn failed. Check the monster limit and other test mods.");
        }
        finally
        {
            requested = null;
        }
    }

    private void EndRun(Run run)
    {
        if (ReferenceEquals(testRun, run)) Restore();
    }

    private void Restore()
    {
        if (testRun is null) return;
        testRun = null;
        if (fixEnabled != null)
        {
            fixEnabled.Value = initialFixEnabled;
            fixEnabled = null;
        }
        CombatDirector.cvDirectorCombatDisable.SetString(previousDisable ? "1" : "0");
    }

    private void OnDestroy()
    {
        Run.onRunStartGlobal -= StartRun;
        Run.onRunDestroyGlobal -= EndRun;
        SceneDirector.onPrePopulateMonstersSceneServer -= BeforeMonsters;
        Restore();
        harmony?.UnpatchSelf();
    }
}
