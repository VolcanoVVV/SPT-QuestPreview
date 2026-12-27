using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    // Optional dependency. All calls run on the UI thread. Cache misses too, since
    // an older plugin will never gain a newer method while its assembly is loaded.
    internal static class DynamicMapsApi
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly Dictionary<(Type, string), PropertyInfo> Properties = new();
        private static readonly Dictionary<(Type, string), FieldInfo> Fields = new();
        private static readonly Dictionary<(Type, string), EventInfo> Events = new();
        private static readonly Dictionary<(Type, string, Type, Type, Type), MethodInfo> Methods = new();
        private static readonly Dictionary<string, Type> Types = new();
        private static ConditionalWeakTable<object, Snapshot> _definitions = new();
        private static IDynamicMapsVersionAdapter _adapter;
        private static readonly HashSet<string> Missing = new();
        private static ConditionalWeakTable<object, WeakReference<Sprite>> _sprites = new();

        internal static void ReportMissing(string feature)
        {
            if (Missing.Add(feature))
                ObjectsPreviewPlugin.LogWarning("Dynamic Maps feature unavailable: " + feature);
        }

        internal static string DescribeCapabilities()
        {
            Type view = FindLoadedType("MapView");
            Type controller = FindLoadedType("MainMapController");
            bool center = Method(controller, "Center", new[] { typeof(Vector3), typeof(bool) }) != null ||
                Method(view, "ShiftMapToCoordinate", new[] { typeof(Vector2), typeof(float), typeof(bool) }) != null;
            bool marker = QuestFactoryMethod(new[] { typeof(Vector3), typeof(string) }) != null ||
                QuestFactoryMethod(new[] { typeof(Vector3), typeof(string), typeof(string) }) != null;
            bool svg = LayerFactory(FindLoadedType("MapLayerDef")) != null;
            bool floor = Method(view, "SelectLevelByCoords", new[] { typeof(Vector3) }) != null;
            bool overlay = view != null && Property(view, "MapMarkerContainer") != null;
            return $"Dynamic Maps adapter={AdapterId} center={center} markerFactory={marker} svg={svg} floor={floor} overlay={overlay}";
        }

        private sealed class Snapshot
        {
            internal int Frame;
            internal List<object> Maps;
        }

        internal static void Reset()
        {
            _definitions = new ConditionalWeakTable<object, Snapshot>();
            _adapter = null;
            _sprites = new ConditionalWeakTable<object, WeakReference<Sprite>>();
            Missing.Clear();
            Types.Clear();
            Properties.Clear();
            Fields.Clear();
            Events.Clear();
            Methods.Clear();
        }

        private static Type Utility(string name)
        {
            if (!Types.TryGetValue(name, out Type type))
                Types[name] = type = Type.GetType("DynamicMaps.Utils." + name + ", DynamicMaps", false) ?? FindLoadedType(name);
            return type;
        }

        internal static Type QuestUtils => Utility("QuestUtils");

        internal static string AdapterId => EnsureAdapter().Id;

        private static IDynamicMapsVersionAdapter EnsureAdapter()
        {
            if (_adapter != null)
                return _adapter;

            IDynamicMapsVersionAdapter current = new DynamicMaps14Adapter();
            if (current.IsAvailable)
                return _adapter = current;

            current = new DynamicMapsLegacyAdapter();
            return _adapter = current.IsAvailable ? current : new DynamicMapsUnavailableAdapter();
        }

        internal static Type FindLoadedType(string name)
        {
            string key = "component:" + name;
            if (Types.TryGetValue(key, out Type cached)) return cached;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(assembly.GetName().Name, "DynamicMaps", StringComparison.OrdinalIgnoreCase))
                    continue;
                Type direct = assembly.GetType("DynamicMaps.UI.Components." + name, false);
                if (direct != null) return Types[key] = direct;
                // Allow namespace changes without scanning unrelated IL2CPP assemblies.
                Type[] candidates;
                try { candidates = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { candidates = ex.Types; }
                foreach (Type candidate in candidates)
                    if (candidate?.Name == name) return Types[key] = candidate;
                Types[key] = null;
            }
            return null;
        }

        internal static MethodInfo LayerFactory(Type definition)
        {
            if (definition == null) return null;
            MethodInfo factory = Method(FindLoadedType("MapLayer"), "Create",
                new[] { typeof(GameObject), typeof(string), definition, typeof(float) });
            return factory != null && factory.IsStatic && typeof(Component).IsAssignableFrom(factory.ReturnType)
                ? factory : null;
        }

        private static T Find<T>(Type type, string name, Func<Type, string, T> lookup) where T : MemberInfo
        {
            for (; type != null; type = type.BaseType)
            {
                T member = lookup(type, name);
                if (member != null) return member;
            }
            return null;
        }

        internal static FieldInfo Field(Type type, string name)
        {
            if (!Fields.TryGetValue((type, name), out FieldInfo value))
                Fields[(type, name)] = value = Find(type, name, (t, n) => t.GetField(n, All | BindingFlags.DeclaredOnly));
            return value;
        }

        internal static PropertyInfo Property(Type type, string name)
        {
            if (!Properties.TryGetValue((type, name), out PropertyInfo value))
                Properties[(type, name)] = value = Find(type, name, (t, n) => t.GetProperty(n, All | BindingFlags.DeclaredOnly));
            return value;
        }

        internal static EventInfo Event(Type type, string name)
        {
            if (!Events.TryGetValue((type, name), out EventInfo value))
                Events[(type, name)] = value = type.GetEvent(name, All);
            return value;
        }

        // A name alone is used for unique methods. Overloads are keyed by each
        // argument type, in particular AddMapMarker(MapMarkerDef) vs (MapMarker).
        internal static MethodInfo Method(Type type, string name, Type[] signature = null)
        {
            if (type == null) return null;
            int count = signature?.Length ?? 0;
            if (signature != null && count > 3)
                return type.GetMethod(name, All, null, signature, null);
            var key = (type, signature != null && count == 0 ? name + "()" : name, count > 0 ? signature[0] : null,
                count > 1 ? signature[1] : null, count > 2 ? signature[2] : null);
            if (!Methods.TryGetValue(key, out MethodInfo value))
                Methods[key] = value = signature == null ? Find(type, name, (t, n) => t.GetMethod(n, All | BindingFlags.DeclaredOnly)) :
                    type.GetMethod(name, All, null, signature, null);
            return value;
        }

#if IL2CPP
        internal static PropertyInfo NativeMember(Type type, string name) => Property(type, name);
#else
        internal static FieldInfo NativeMember(Type type, string name) => Field(type, name);
#endif

        internal static object Read(object source, string name) =>
            source == null ? null : Property(source.GetType(), name)?.GetValue(source, null) ?? ReadField(source, name);

        private static object ReadField(object source, string name) =>
            source == null ? null : Field(source.GetType(), name)?.GetValue(source);

        // Dropdowns belong to a screen. Never pin an obsolete screen or carry its
        // lazily enumerated definitions over to another screen or another frame.
        internal static IEnumerable Definitions(object screen, int frame)
        {
            object dropdown = Read(screen, "_mapSelectDropdown");
            if (dropdown == null) return null;
            Snapshot snapshot = _definitions.GetOrCreateValue(dropdown);
            if (snapshot.Maps != null && snapshot.Frame == frame) return snapshot.Maps;
            if (!(Method(dropdown.GetType(), "GetMapDefs", Type.EmptyTypes)?.Invoke(dropdown, null) is IEnumerable source))
                return null;
            var maps = new List<object>();
            foreach (object definition in source) maps.Add(definition);
            snapshot.Frame = frame;
            return snapshot.Maps = maps;
        }

        internal static Sprite LoadLayer(object layer)
        {
            if (layer == null) return null;
            if (_sprites.TryGetValue(layer, out var weak) && weak.TryGetTarget(out Sprite cached) && cached != null)
                return cached;
            Sprite sprite = EnsureAdapter().LoadLayer(layer);
            if (sprite != null)
            {
                // Keep no ownership of map textures or destroyed screen definitions.
                _sprites.Remove(layer);
                _sprites.Add(layer, new WeakReference<Sprite>(sprite));
            }
            return sprite;
        }

        internal static object CreateMarker(Vector3 position, string name, string description)
        {
            return EnsureAdapter().CreateMarker(position, name, description);
        }

        private static void ZoomLegacy(object mapView, float targetZoom)
        {
            try
            {
                Type viewType = mapView.GetType();
                PropertyInfo zoomMinProperty = Property(viewType, "ZoomMin");
                PropertyInfo zoomMaxProperty = Property(viewType, "ZoomMax");
                PropertyInfo zoomCurrentProperty = Property(viewType, "ZoomCurrent");
                MethodInfo setZoom = Method(viewType, "SetMapZoom");
                if (zoomMinProperty == null || zoomMaxProperty == null || zoomCurrentProperty == null || setZoom == null)
                {
                    return;
                }

                float zoomMin = (float)zoomMinProperty.GetValue(mapView, null);
                float zoomMax = (float)zoomMaxProperty.GetValue(mapView, null);
                if (zoomMax <= zoomMin)
                {
                    return;
                }

                float target = zoomMin + targetZoom * (zoomMax - zoomMin);
                float current = (float)zoomCurrentProperty.GetValue(mapView, null);
                if (current >= target)
                {
                    return;
                }

                setZoom.Invoke(mapView, new object[] { target, 0.25f, true, false });
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to zoom the Dynamic Maps view: " + ex.Message);
            }
        }

        internal static bool Center(object screen, object view, Vector3 map, float targetZoom)
        {
            if (view == null) return false;
            try
            {
                var adapter = EnsureAdapter();
                if (adapter.Center(screen, view, map, targetZoom)) return true;
                if (adapter is DynamicMaps14Adapter)
                    return CenterLegacyOrController(screen, view, map, targetZoom);
            }
            catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("Dynamic Maps centering", ex); }
            return false;
        }

        internal static MethodInfo QuestFactoryMethod(Type[] signature) =>
            Method(QuestUtils, "CreateQuestMapMarkerDef", signature);

        internal static Sprite InvokeLayerLoader(object layer, bool preferTextureUtility)
        {
            Type layerType = layer?.GetType();
            if (layerType == null)
                return null;
            var signature = new[] { layerType };
            MethodInfo load = null;
            if (preferTextureUtility)
            {
                load = Method(Utility("TextureUtils"), "GetOrLoadMapSprite", signature) ??
                    CompatibleMethod(Utility("TextureUtils"), "GetOrLoadMapSprite", layerType) ??
                    Method(Utility("SvgUtils"), "GetOrLoadCachedSprite", signature) ??
                    CompatibleMethod(Utility("SvgUtils"), "GetOrLoadCachedSprite", layerType);
            }
            else
            {
                load = Method(Utility("SvgUtils"), "GetOrLoadCachedSprite", signature) ??
                    CompatibleMethod(Utility("SvgUtils"), "GetOrLoadCachedSprite", layerType) ??
                    Method(Utility("TextureUtils"), "GetOrLoadMapSprite", signature) ??
                    CompatibleMethod(Utility("TextureUtils"), "GetOrLoadMapSprite", layerType);
            }
            return load?.Invoke(null, new[] { layer }) as Sprite;
        }

        private static MethodInfo CompatibleMethod(Type type, string name, Type argumentType)
        {
            if (type == null || argumentType == null)
                return null;
            foreach (MethodInfo method in type.GetMethods(All))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (string.Equals(method.Name, name, StringComparison.Ordinal) && parameters.Length == 1 &&
                    parameters[0].ParameterType.IsAssignableFrom(argumentType))
                    return method;
            }
            return null;
        }

        internal static object InvokeMarkerFactory(Vector3 position, string name, string description, bool preferShortSignature)
        {
            const string factory = "CreateQuestMapMarkerDef";
            MethodInfo shortMethod = Method(QuestUtils, factory, new[] { typeof(Vector3), typeof(string) });
            MethodInfo longMethod = Method(QuestUtils, factory, new[] { typeof(Vector3), typeof(string), typeof(string) });
            if (preferShortSignature && shortMethod != null)
                return shortMethod.Invoke(null, new object[] { position, name });
            if (longMethod != null)
                return longMethod.Invoke(null, new object[] { position, name, description });
            return shortMethod?.Invoke(null, new object[] { position, name });
        }

        internal static bool CenterLegacyOrController(object screen, object view, Vector3 map, float targetZoom)
        {
            MethodInfo shift = Method(view.GetType(), "ShiftMapToCoordinate", new[] { typeof(Vector2), typeof(float), typeof(bool) });
            if (shift != null)
            {
                ZoomLegacy(view, targetZoom);
                shift.Invoke(view, new object[] { new Vector2(map.x, map.y), 0.25f, false });
                return true;
            }
            return CenterWithController(screen, view, map, targetZoom);
        }

        internal static bool CenterWithController(object screen, object view, Vector3 map, float targetZoom)
        {
            // 1.4 owns position and floor on the controller. Center expects world
            // coordinates and may reset zoom, so restore the closer zoom afterwards.
            object controller = Read(screen, "_mainController");
            MethodInfo center = Method(controller?.GetType(), "Center", new[] { typeof(Vector3), typeof(bool) });
            if (center == null || !ReferenceEquals(Read(screen, "MapView"), view)) return false;
            object viewport = Read(controller, "_viewport");
            float previous = Read(viewport, "NormalizedZoom") is float zoom ? zoom : 0f;
            if (Read(view, "SelectedLevel") is int floor)
                Method(controller.GetType(), "ChangeLevel", new[] { typeof(int) })?.Invoke(controller, new object[] { floor });
            center.Invoke(controller, new object[] { new Vector3(map.x, map.z, map.y), false });
            if (viewport != null && Read(viewport, "NormalizedZoom") is float current)
            {
                float desired = Math.Max(previous, targetZoom);
                if (current < desired)
                    Method(viewport.GetType(), "SetNormalizedZoom", new[] { typeof(float) })?.Invoke(viewport, new object[] { desired });
            }
            return true;
        }
    }
}
