// Production scheduler, data transport, geometry and cache writer with no EFT process.
// Only the scene lookup, inventory event source, HTTP and the UI surface are simulated.
using EFT.Interactive;
using UnityEngine;
using TriggerArray = Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<EFT.Interactive.TriggerWithId>;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    public sealed class Il2CppArrayBase<T> : List<T>
    {
        public int Length => Count;
    }
}
namespace UnityEngine
{
    public enum FindObjectsInactive { Include }
    public enum FindObjectsSortMode { None }
    public static class Time { public static float unscaledTime; }
    public static class Object
    {
        public static TriggerArray Scene = new();
        public static int Searches;
        public static TriggerArray FindObjectsByType<T>(FindObjectsInactive inactive, FindObjectsSortMode sort)
        {
            Searches++;
            return Scene;
        }
    }
    public static class Resources
    {
        public static TriggerArray FindObjectsOfTypeAll<T>() => throw new Exception("Unexpected fallback");
    }
    public record struct Vector2(float x, float y)
    {
        public float sqrMagnitude => x * x + y * y;
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
    }
    public record struct Vector3(float x, float y, float z)
    {
        public static Vector3 Scale(Vector3 a, Vector3 b) => new(a.x*b.x, a.y*b.y, a.z*b.z);
        public static Vector3 operator *(Vector3 a, float n) => new(a.x*n, a.y*n, a.z*n);
        public static Vector3 operator /(Vector3 a, float n) => a * (1/n);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x, a.y+b.y, a.z+b.z);
    }
    public static class Mathf
    {
        public const float PI = MathF.PI;
        public static float Abs(float a) => MathF.Abs(a);
        public static float Cos(float a) => MathF.Cos(a);
        public static float Sin(float a) => MathF.Sin(a);
    }
    public record struct Bounds(Vector3 min, Vector3 max, Vector3 center);
    public class Collider
    {
        public T TryCast<T>() where T : class => this as T;
        public Bounds bounds => new(new(-2,-2,-2), new(2,2,2), default);
        public int GetInstanceID() => GetHashCode();
    }
    public class BoxCollider : Collider
    {
        public Vector3 size = new(4, 4, 4);
        public Vector3 center;
        public Transform transform = new();
    }
    public class Transform { public Vector3 TransformPoint(Vector3 point) => point; }
}
namespace EFT.Interactive
{
    public class TriggerWithId(string id, params Collider[] colliders)
    {
        public static int Visits;
        public static int FailuresRemaining;
        public string Id => id;
        public TriggerWithId gameObject => this;
        public TriggerWithId scene => this;
        public bool IsValid() => true;
        public Collider[] GetComponentsInChildren<T>(bool includeInactive)
        {
            Visits++;
            if (FailuresRemaining > 0)
            {
                FailuresRemaining--;
                throw new InvalidOperationException("Simulated unavailable collider");
            }
            return colliders;
        }
    }
}
namespace Comfort.Common { public static class Singleton<T> { public static T Instance; } }
namespace EFT
{
    public class GameWorld { public Player MainPlayer = new(); }
    public class Player { public string Location = "Woods"; }
}
namespace EFT.InventoryLogic
{
    public class Item { }
    public class AddItemEventArgs { }
    public class RemoveItemEventArgs { }
    public class RefreshItemEventArgs { }
    public class ItemController
    {
        public event Action<AddItemEventArgs> AddItemEvent;
        public event Action<RemoveItemEventArgs> RemoveItemEvent;
        public event Action<RefreshItemEventArgs> RefreshItemEvent;
        public void Change()
        {
            AddItemEvent?.Invoke(new());
            RefreshItemEvent?.Invoke(new());
            RemoveItemEvent?.Invoke(new());
        }
    }
    public class InventoryController : ItemController
    {
        public InventoryController Inventory => this;
        public int Reads;
        public IEnumerable<Item> GetAllItemByTemplate(string id) { Reads++; return [new()]; }
    }
}
namespace BepInEx { public static class Paths { public static string ConfigPath; } }
namespace SPTushonka.Common.Http
{
    internal static class RequestHandler
    {
        public static readonly object HttpClient = new();
        internal static int Calls;
        internal static Task<string> GetJsonAsync(string route)
        {
            Calls++;
            return Task.FromResult("""{"schemaVersion":1,"revision":1,"full":true,"quests":[]}""");
        }
        internal static Task<string> PostJsonAsync(string route, string data) => GetJsonAsync(route);
    }
}
namespace ObjectsPreview
{
    internal enum AreaLearningMode { OnDemand, Automatic, Off }
    internal static class Settings
    {
        internal static AreaLearningMode Learning;
        internal static bool MeasurePerformance = true;
    }
    internal static class ObjectsPreviewPlugin
    {
        public static List<string> Logs = [];
        public static void LogInfo(string value) => Logs.Add(value);
        public static void LogDebug(string value) { }
        public static void WarnOnce(string name, Exception ex)
        {
            if (name == "area capture" && ex.Message == "Simulated unavailable collider") return;
            throw new Exception(name, ex);
        }
        public static void LogWarning(string value) => throw new Exception(value);
    }
    internal static class UiText { internal const string AreaCounts = "{0}/{1}", MissingAreas = "", MissingAreasEnd = "", StaticCenter = ""; }
}
namespace ObjectsPreview.UI
{
    static class ItemIconCache { internal const int PendingCount = 0; }
    static class ObjectiveRuntimeScheduler { internal const int Count = 0; }
    static class TooltipRuntimeScheduler { internal const int Count = 0; }
    static class RuntimeComponentScheduler { internal const int Count = 0; }
}
namespace ObjectsPreview.Conditions
{
    static class SpatialObjectiveResolver
    {
        public static bool IsSpecificMap(string map) => !string.IsNullOrWhiteSpace(map) && map != "any";
    }
}
namespace ObjectsPreview.Models
{
    class CombatObjectivePreview { public List<string> ZoneIds => []; public bool UnderArtilleryFire => false; }
}
namespace ObjectsPreview.Integrations
{
    static class DynamicMapsBridge { public static bool IsInRaid = true, IsAvailable = true; }
    class StaticObjectiveLocation { public string MapInternalName => ""; public Vector3 MapPosition => default; }
    static class StaticObjectiveLocationProvider
    {
        public static bool TryGetLocationsByZoneIds(IList<string> ids, out List<StaticObjectiveLocation> list)
        {
            list = [];
            return false;
        }
    }
    static class ArtilleryAreaProvider
    {
        public static bool TryResolveAll(IList<string> ids, out List<ObjectiveAreaPreview> list)
        {
            list = [new ObjectiveAreaPreview { Kind = ObjectiveAreaKind.Artillery }];
            return true;
        }
    }
}
