using System;
using System.Collections.Generic;

namespace ObjectsPreview.Addons
{
    public static class QuestPreviewApi
    {
        private static Func<string, string, string[]> _resolvers;
        private static Func<string, string, string> _notes;
        internal static int Revision { get; private set; }

        // Main thread only. Return null when the objective is unknown to the addon.
        public static IDisposable RegisterMapResolver(Func<string, string, string[]> resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            _resolvers += resolver;
            Revision++;
            return new Registration(() => _resolvers -= resolver);
        }

        public static IDisposable RegisterObjectiveNote(Func<string, string, string> provider)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            _notes += provider;
            return new Registration(() => _notes -= provider);
        }

        internal static IEnumerable<string> Notes(string quest, string condition)
        {
            if (_notes == null) yield break;
            foreach (Func<string, string, string> provider in _notes.GetInvocationList())
            {
                string value;
                try { value = provider(quest, condition); }
                catch (Exception ex)
                {
                    ObjectsPreviewPlugin.WarnOnce("addon objective note", ex);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(value)) continue;
                value = value.Trim();
                if (value.Length > 512) value = value.Substring(0, 511) + "…";
                yield return value.Replace("<", "＜").Replace(">", "＞");
            }
        }

        private sealed class Registration : IDisposable
        {
            private Action _unregister;
            internal Registration(Action unregister) => _unregister = unregister;
            public void Dispose()
            {
                if (_unregister == null) return;
                _unregister();
                _unregister = null;
                Revision++;
            }
        }

        internal static void Resolve(string quest, string condition, List<string> maps)
        {
            if (_resolvers == null) return;
            foreach (Func<string, string, string[]> resolve in _resolvers.GetInvocationList())
            {
                try
                {
                    var extra = resolve(quest, condition);
                    if (extra == null) continue;
                    foreach (string item in extra)
                    {
                        string id = item?.Trim();
                        if (!Conditions.SpatialObjectiveResolver.IsSpecificMap(id)) continue;
                        if (!maps.Exists(key => string.Equals(key, id, StringComparison.OrdinalIgnoreCase)))
                            maps.Add(id);
                    }
                }
                catch (Exception ex) { ObjectsPreviewPlugin.WarnOnce("addon map resolver", ex); }
            }
        }

        internal static void Shutdown() { _resolvers = null; _notes = null; Revision++; }
    }
}
