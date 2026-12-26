using System;
using System.Reflection;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    // Dynamic Maps has kept the public concepts stable while moving the actual
    // implementation between versions.  The bridge talks to this small seam so
    // a minor map update only needs a new strategy here.
    internal interface IDynamicMapsVersionAdapter
    {
        string Id { get; }
        bool IsAvailable { get; }
        Sprite LoadLayer(object layer);
        object CreateMarker(Vector3 position, string name, string description);
        bool Center(object screen, object view, Vector3 map, float targetZoom);
    }

    internal abstract class DynamicMapsVersionAdapter : IDynamicMapsVersionAdapter
    {
        public abstract string Id { get; }
        public abstract bool IsAvailable { get; }
        public abstract Sprite LoadLayer(object layer);
        public abstract object CreateMarker(Vector3 position, string name, string description);
        public abstract bool Center(object screen, object view, Vector3 map, float targetZoom);
    }

    internal sealed class DynamicMaps14Adapter : DynamicMapsVersionAdapter
    {
        public override string Id => "1.4+";

        public override bool IsAvailable =>
            DynamicMapsApi.QuestFactoryMethod(new[] { typeof(Vector3), typeof(string) }) != null &&
            DynamicMapsApi.FindLoadedType("MainMapController") != null;

        public override Sprite LoadLayer(object layer) =>
            DynamicMapsApi.InvokeLayerLoader(layer, preferTextureUtility: true);

        public override object CreateMarker(Vector3 position, string name, string description) =>
            DynamicMapsApi.InvokeMarkerFactory(position, name, description, preferShortSignature: true);

        public override bool Center(object screen, object view, Vector3 map, float targetZoom) =>
            DynamicMapsApi.CenterWithController(screen, view, map, targetZoom);
    }

    internal sealed class DynamicMapsLegacyAdapter : DynamicMapsVersionAdapter
    {
        public override string Id => "legacy";

        public override bool IsAvailable =>
            DynamicMapsApi.QuestFactoryMethod(new[] { typeof(Vector3), typeof(string), typeof(string) }) != null ||
            DynamicMapsApi.FindLoadedType("MapView") != null;

        public override Sprite LoadLayer(object layer) =>
            DynamicMapsApi.InvokeLayerLoader(layer, preferTextureUtility: false);

        public override object CreateMarker(Vector3 position, string name, string description) =>
            DynamicMapsApi.InvokeMarkerFactory(position, name, description, preferShortSignature: false);

        public override bool Center(object screen, object view, Vector3 map, float targetZoom) =>
            DynamicMapsApi.CenterLegacyOrController(screen, view, map, targetZoom);
    }

    internal sealed class DynamicMapsUnavailableAdapter : DynamicMapsVersionAdapter
    {
        public override string Id => "unavailable";
        public override bool IsAvailable => false;
        public override Sprite LoadLayer(object layer) => null;
        public override object CreateMarker(Vector3 position, string name, string description) => null;
        public override bool Center(object screen, object view, Vector3 map, float targetZoom) => false;
    }
}
