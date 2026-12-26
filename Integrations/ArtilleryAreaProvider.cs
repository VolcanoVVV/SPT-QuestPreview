using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static class ArtilleryAreaProvider
    {
        internal static bool TryResolveAll(IList<string> maps, out List<ObjectiveAreaPreview> previews)
        {
            previews = new List<ObjectiveAreaPreview>();
            try
            {
                // IL2CPP dictionaries do not implement managed IEnumerable.
                var configs = Singleton<GlobalConfiguration>.Instance?.ArtilleryShelling?.ArtilleryMapsConfigs;
                if (configs == null) return false;
                foreach (var pair in configs)
                {
                    string map = MapNameCatalog.Canonicalize(pair.Key);
                    if (string.IsNullOrEmpty(map) || !AreaGeometryProvider.MapMatches(map, maps)) continue;
                    var zones = pair.Value?.ShellingZones;
                    if (zones == null) continue;
                    var area = new ObjectiveAreaPreview
                    {
                        MapInternalName = map,
                        Kind = ObjectiveAreaKind.Artillery,
                        IsExact = true
                    };
                    Vector3 sum = Vector3.zero;
                    foreach (var zone in zones)
                    {
                        if (zone == null || !zone.UsedInPlanedShelling || !zone.IsActive) continue;
                        var shape = new ObjectiveAreaShape();
                        var bounds = zone.ZoneBounds;
                        if (bounds != null && bounds.Count >= 3 && bounds.Count <= 256)
                        {
                            for (int i = 0; i < bounds.Count; i++) shape.Points.Add(bounds[i]);
                        }
                        else
                        {
                            if (!TryGrid(zone.Center, zone.Points, zone.GridStep, zone.Rotate, shape)) continue;
                            area.IsExact = false;
                        }
                        if (!string.IsNullOrEmpty(zone.TriggerExclude) || !string.IsNullOrEmpty(zone.TriggerInclude))
                            area.IsExact = false;
                        area.Shapes.Add(shape);
                        sum += new Vector3(zone.Center.x, zone.Center.z, zone.Center.y);
                    }
                    area.ZoneCount = area.Shapes.Count;
                    if (area.ZoneCount == 0) continue;
                    area.MapCenter = sum / area.ZoneCount;
                    area.DisplaySource = UiText.ActiveShelling + area.ZoneCount +
                        (area.IsExact ? UiText.AreaUnit : UiText.Approximate);
                    previews.Add(area);
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to read planned shelling zones: " + ex.Message);
            }
            previews.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.MapInternalName, b.MapInternalName));
            return previews.Count > 0;
        }

        internal static bool TryGrid(Vector3 center, Vector2 points, Vector2 step, float rotation,
            ObjectiveAreaShape shape)
        {
            float[] corners = GridCorners(center.x, center.z, points.x, points.y, step.x, step.y, rotation);
            if (corners == null) return false;
            for (int i = 0; i < corners.Length; i += 2)
                shape.Points.Add(new Vector2(corners[i], corners[i + 1]));
            return true;
        }

        // Pure X/Z geometry for offline validation without loading native Unity.
        internal static float[] GridCorners(float centerX, float centerZ, float columns, float rows,
            float stepX, float stepZ, float rotation)
        {
            if (columns <= 1 || rows <= 1 || stepX <= 0 || stepZ <= 0) return null;
            double radians = rotation * Math.PI / 180.0;
            float cos = (float)Math.Cos(radians), sin = (float)Math.Sin(radians);
            float halfX = (columns - 1) * stepX * 0.5f, halfZ = (rows - 1) * stepZ * 0.5f;
            var corners = new float[8];
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -halfX : halfX, z = i == 0 || i == 3 ? -halfZ : halfZ;
                float worldX = centerX + x * cos + z * sin, worldZ = centerZ - x * sin + z * cos;
                if (!float.IsFinite(worldX) || !float.IsFinite(worldZ)) return null;
                corners[i * 2] = worldX;
                corners[i * 2 + 1] = worldZ;
            }
            return corners;
        }
    }
}
