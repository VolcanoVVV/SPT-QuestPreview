using System.Collections;
using System.Reflection;

namespace ObjectsPreview.Server;

internal static partial class ZoneMetadataSourceDiscovery
{
    private static void CollectWttInternalSource(
        IServiceProvider services,
        List<ZoneSourceBatch> output)
    {
        Type? serviceType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(
                "WTTServerCommonLib.Services.WTTCustomQuestZoneService",
                false))
            .FirstOrDefault(type => type != null);
        if (serviceType == null)
        {
            return;
        }

        try
        {
            object? service = services.GetService(serviceType);
            MethodInfo? getZones = serviceType.GetMethod(
                "GetZones",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (service != null && getZones?.Invoke(service, null) is IEnumerable zones)
            {
                AddObjectBatch(output, "provider:WTT", zones);
            }
        }
        catch
        {
            // WTT is an optional source.
        }
    }
}
