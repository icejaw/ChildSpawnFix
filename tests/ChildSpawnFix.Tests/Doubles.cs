// Minimal game boundaries for the offline simulation. Neither plugin includes this file.
#nullable disable
using BepInEx.Configuration;
using UnityEngine;
namespace BepInEx.Configuration
{
    public class ConfigEntry<T> { public T Value; }
    public class ConfigFile
    {
        private readonly Dictionary<(string, string), object> entries = new();
        public ConfigEntry<T> Bind<T>(string group, string name, T value, string help)
        {
            var entry = new ConfigEntry<T> { Value = value };
            entries[(group, name)] = entry;
            return entry;
        }
        public bool TryGetEntry<T>(string group, string name, out ConfigEntry<T> entry) =>
            (entry = entries.GetValueOrDefault((group, name)) as ConfigEntry<T>) != null;
    }
}
namespace BepInEx
{
    public class BepInPlugin : Attribute { public BepInPlugin(string id, string name, string version) {} }
    public class BepInProcess : Attribute { public BepInProcess(string name) {} }
    public class BaseUnityPlugin
    {
        public static implicit operator bool(BaseUnityPlugin plugin) => plugin is not null;
        public ConfigFile Config = new();
        public BaseUnityPlugin Logger => this;
        public void LogInfo(string message) {}
        public void LogWarning(string message) {}
    }
}
namespace BepInEx.Bootstrap
{
    public class PluginInfo { public BaseUnityPlugin Instance; }
    public static class Chainloader { public static Dictionary<string, PluginInfo> PluginInfos = new(); }
}
namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type target, string name) {} }
    public class HarmonyPostfix : Attribute {}
    public class HarmonyPrefix : Attribute {}
    public class Harmony
    {
        public static Harmony CreateAndPatchAll(Type type, string id) => new();
        public void UnpatchSelf() {}
    }
}
namespace UnityEngine.Networking { public static class NetworkServer { public static bool active; } }
namespace UnityEngine.Rendering { public enum GraphicsDeviceType { Default, Null } }
namespace UnityEngine
{
    public record struct Keyframe(float time, float value, float inTangent, float outTangent);
    public class AnimationCurve(params Keyframe[] keys)
    {
        // Unity interpolates unweighted keyframes with cubic Hermite segments.
        public float Evaluate(float t)
        {
            if (t <= keys[0].time) return keys[0].value;
            for (int i = 1; i < keys.Length; i++)
            {
                var a = keys[i-1];
                var b = keys[i];
                if (t > b.time) continue;
                float dt = b.time - a.time;
                float x = (t - a.time) / dt;
                float y = 1 - x;
                return a.value * y*y*(1+2*x) + b.value * x*x*(1+2*y)
                    + dt*x*y*(a.outTangent*y - b.inTangent*x);
            }
            return keys[^1].value;
        }
    }
    public static class SystemInfo { public static Rendering.GraphicsDeviceType graphicsDeviceType; }
    public static class Application { public static bool isBatchMode; }
    public enum KeyCode { F8, F9, F10 }
    public enum QueryTriggerInteraction { Ignore }
    public static class Input { public static KeyCode? pressed; public static bool GetKeyDown(KeyCode key) => key == pressed; }
    public static class Time { public static float timeScale = 1; }
    public class GameObject
    {
        public static implicit operator bool(GameObject o) => o is not null;
        public object component;
        public RoR2.TeamIndex team;
        public Vector3 position;
        public bool TryGetComponent<T>(out T value) where T : class => (value = component as T) != null;
    }
    public record struct Vector3(float x, float y, float z)
    {
        public static Vector3 up => new(0,1,0);
        public float magnitude => MathF.Sqrt(x*x + y*y + z*z);
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 normal) => new(v.x, 0, v.z);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a, float k) => new(a.x*k,a.y*k,a.z*k);
    }
    public struct Quaternion { public static Quaternion LookRotation(Vector3 v) => new(); }
    public static class Mathf { public static float Abs(float x) => MathF.Abs(x); }
    // Level camera three metres above a flat floor and five metres behind the player.
    public class Camera : GameObject
    {
        public GameObject transform = new() { position = new(0, 3, -5) };
        public (Vector3 origin, Vector3 direction) ViewportPointToRay(Vector3 point) =>
            (transform.position, new((point.x-.5f)*2, (point.y-.5f)*1.2f, 1));
        public Vector3 WorldToViewportPoint(Vector3 point)
        {
            var p = point - transform.position;
            return new(.5f + p.x/(2*p.z), .5f + p.y/(1.2f*p.z), p.z);
        }
    }
    public static class Physics
    {
        public static bool occupied, blocked;
        public static bool Raycast((Vector3 origin, Vector3 direction) ray, out (Vector3 point, Vector3 normal) hit,
            float range, int mask, QueryTriggerInteraction triggers)
        {
            float t = -ray.origin.y / ray.direction.y;
            hit = (ray.origin + ray.direction*t, Vector3.up);
            return t > 0 && t * ray.direction.magnitude <= range;
        }
        public static bool CheckCapsule(Vector3 a, Vector3 b, float r, int mask, QueryTriggerInteraction triggers) => occupied;
        public static bool Linecast(Vector3 a, Vector3 b, int mask, QueryTriggerInteraction triggers) => blocked;
    }
}
namespace EntityStates.ChildMonster
{
    public class SpawnState { public RoR2.Machine outer = new(); public void OnEnter() {} }
}
namespace RoR2.ExpansionManagement
{
    public class ExpansionRequirementComponent { public GameObject requiredExpansion = new(); }
}
namespace RoR2
{
    public class Machine : GameObject
    {
        public Machine commonComponents => this;
        public Machine modelLocator => this;
        public GameObject modelTransform = new();
    }
    public class PrintController
    {
        public bool enabled = true;
        public float startingPrintHeight = 4f;
        public float maxPrintHeight = -1f;
        public float printTime = 3f;
        public AnimationCurve printCurve = new(new Keyframe(0,0,0,0), new Keyframe(1,1,0,0));
    }
    public class LayerIndex { public int mask; public static LayerIndex world = new(), playerBody = new(), enemyBody = new(); }
    public class Stage : GameObject { public static Stage instance = new(); public bool completed; }
    public class SceneDirector { public static Action<SceneDirector> onPrePopulateMonstersSceneServer; }
    public class CombatDirector
    {
        public static CombatDirector cvDirectorCombatDisable = new();
        public bool value;
        public void SetString(string s) => value = s == "1";
    }
    public class Run : GameObject
    {
        public static Action<Run> onRunStartGlobal, onRunDestroyGlobal;
        public static Run instance;
        public static bool expansion;
        public bool isGameOverServer;
        public bool IsExpansionEnabled(GameObject requirement) => expansion;
    }
    public static class RoR2Application { public static bool isInSinglePlayer; }
    public static class Chat { public static string last; public static void AddMessage(string message) => last = message; }
    public class LocalUserManager : GameObject
    {
        public static LocalUserManager GetFirstLocalUser() => new();
        public LocalUserManager cachedBody => this;
        public LocalUserManager cameraRigController => this;
        public Vector3 footPosition;
        public Camera sceneCam = new();
        public bool isUIFocused;
    }
    public class CharacterMaster : GameObject
    {
        public HealthComponent health;
        public void TrueKill() => health.Suicide(null, null, default);
        public GameObject bodyPrefab = new() { component = new ExpansionManagement.ExpansionRequirementComponent() };
    }
    public static class MasterCatalog
    {
        public static GameObject child = new() { component = new CharacterMaster() };
        public static GameObject FindMasterPrefab(string name) => name == "ChildMaster" ? child : null;
    }
    public enum TeamIndex { None, Neutral, Player, Monster, Lunar, Void, EndOfTheCycle }
    public struct DamageTypeCombo {}
    public class HealthComponent : GameObject
    {
        public bool alive = true;
        public Action died;
        public void Suicide(GameObject attacker, GameObject inflictor, DamageTypeCombo damage)
        {
            if (!alive) throw new InvalidOperationException("Already dead");
            alive = false;
            died();
        }
    }
    public class CharacterBody : GameObject
    {
        public bool isPlayerControlled;
        public CharacterMaster master;
        public HealthComponent healthComponent = new();
    }
    public class TeamComponent : GameObject
    {
        private static readonly Dictionary<TeamIndex, List<TeamComponent>> members = new();
        public static List<TeamComponent> GetTeamMembers(TeamIndex index)
        {
            if (!members.TryGetValue(index, out var list)) members[index] = list = new();
            return list;
        }
        public static TeamIndex GetObjectTeam(GameObject obj) => obj.team;
        public TeamIndex teamIndex;
        public CharacterBody body = new();
        public TeamComponent(TeamIndex index)
        {
            teamIndex = index;
            GetTeamMembers(index).Add(this);
            body.master = new CharacterMaster { health = body.healthComponent };
            body.healthComponent.died = () => GetTeamMembers(index).Remove(this);
        }
    }
    public class MasterSummon
    {
        public static Action<MasterSummon> onPerform;
        public GameObject masterPrefab, summonerBodyObject;
        public Vector3 position;
        public Quaternion rotation;
        public TeamIndex? teamIndexOverride;
        public bool Perform() { onPerform(this); return true; }
    }
}
