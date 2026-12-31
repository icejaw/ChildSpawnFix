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
    public const string PluginVersion = "1.0.1";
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
        private const float Duration = 3f;
        private const float StartHeight = 2.10f;
        private const float EndHeight = -1f;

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

            // The timing below is specific to the stock three-second sweep.
            if (print.startingPrintHeight != 4f || print.maxPrintHeight != EndHeight || print.printTime != Duration) return;

            print.startingPrintHeight = StartHeight;
            print.printCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                // Keep the opening intact as the Child leans forward and back.
                RevealKey(.80f, .80f, 1f),
                // Ease through the arms-out pose, then resume the original
                // sweep speed about 0.46 s behind the 1.0.0 curve.
                RevealKey(.85f, .83f, .15f),
                RevealKey(1.28f, .89f, .15f),
                RevealKey(1.50f, 1.04f, 1f),
                new Keyframe(1f, 1f, 0f, 0f));
        }

        // Sample the 1.0.0 smoothstep at sourceSeconds. Unity expects the
        // tangent in normalized curve units, scaled by the local playback rate.
        private static Keyframe RevealKey(float seconds, float sourceSeconds, float rate)
        {
            const float smoothstepStart = 1.48f;
            const float scale = (smoothstepStart - EndHeight) / (StartHeight - EndHeight);
            float t = sourceSeconds / Duration;
            float value = 1f - scale * (1f - t * t * (3f - 2f * t));
            float slope = rate * scale * 6f * t * (1f - t);
            return new Keyframe(seconds / Duration, value, slope, slope);
        }
    }
}
