#if IL2CPP && DEBUG
using System;
using System.Reflection;
using ObjectsPreview.Integrations;
using UnityEngine;

namespace ObjectsPreview
{
    internal static partial class NativeSmoke
    {
        // Exercise the installed map controller in isolation. No live screen,
        // player, map state or saved zoom is needed.
        private sealed class MapScreenProbe
        {
            public object _mainController;
            public MapScreenProbe MapView => this;
            public int SelectedLevel => 3;
        }

        private static void CheckMapController()
        {
            Type type = Type.GetType("DynamicMaps.UI.Components.MainMapController, DynamicMaps", false);
            if (type == null) return;
            const BindingFlags constructors = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            object controller = Activator.CreateInstance(type, constructors, null, new object[] { false }, null);
            Type layer = type.Assembly.GetType("DynamicMaps.Data.MapLayerDef", true);
            Type textures = type.Assembly.GetType("DynamicMaps.Utils.TextureUtils", true);
            Check(DynamicMapsApi.Method(textures, "GetOrLoadMapSprite", new[] { layer }) != null,
                "layer sprite signature");
            Check(DynamicMapsApi.Method(DynamicMapsApi.QuestUtils, "CreateQuestMapMarkerDef",
                new[] { typeof(Vector3), typeof(string) }) != null, "marker signature");
            var screen = new MapScreenProbe { _mainController = controller };
            Check(DynamicMapsApi.Center(screen, screen, new Vector3(42f, -51f, 8f), 0.7f), "map center");
            object viewport = DynamicMapsApi.Field(type, "_viewport").GetValue(controller);
            object state = DynamicMapsApi.Read(controller, "State");
            var center = (Vector2)DynamicMapsApi.Field(state.GetType(), "Center").GetValue(state);
            Check(center == new Vector2(42f, -51f), "map axes");
            Check((int)DynamicMapsApi.Field(state.GetType(), "Level").GetValue(state) == 3, "map floor");
            Check((float)DynamicMapsApi.Read(viewport, "NormalizedZoom") >= 0.699f, "map zoom");
            Check(DynamicMapsApi.Center(screen, screen, Vector3.zero, 0.4f) &&
                (float)DynamicMapsApi.Read(viewport, "NormalizedZoom") >= 0.699f, "preserve closer zoom");
            ObjectsPreviewPlugin.LogInfo("Native smoke Dynamic Maps controller PASS");
        }
    }
}
#endif
