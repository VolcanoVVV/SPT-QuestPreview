#if IL2CPP
using System;
using System.Collections.Generic;
using EFT;
using EFT.UI.Matchmaker;
using UnityEngine;
using Location = JsonType.LocationSettings.Location;

namespace ObjectsPreview.UI
{
    // The screen stays active when every shortcut is hidden. It also owns the
    // snapshot, so recycled buttons never subscribe to the quest book themselves.
    internal sealed class LocationSummaryScreen : MonoBehaviour, IRuntimeComponentTick
    {
        public LocationSummaryScreen(IntPtr pointer) : base(pointer) { }

        private sealed class Shortcut
        {
            internal ObjectiveCellInput Input;
            internal Location Source;
            internal RaidObjectives.Target Target;
        }

        private static readonly HashSet<LocationSummaryScreen> Screens = new();
        private readonly List<Shortcut> _buttons = new();
        private readonly RaidObjectives _objectives = new();
        private MatchMakerSelectionLocationScreen _screen;
        private ESideType _side;
        private JsonType.EDateTime _time;
        private bool _pending;
        private float _nextCheck;

        internal void Bind(MatchMakerSelectionLocationScreen screen, Location source, ObjectiveCellInput input)
        {
            _screen = screen;
            Screens.Add(this);
            _buttons.RemoveAll(slot => slot.Input == null);
            var button = _buttons.Find(slot => slot.Input == input);
            if (button == null)
            {
                button = new Shortcut { Input = input };
                _buttons.Add(button);
            }
            button.Source = source;
            input.Configure(input.ShowTooltip, null, () => _objectives.Build(button.Target));
            if (input.gameObject.activeSelf) input.gameObject.SetActive(false);
            Schedule();
        }

        private void OnEnable() => Schedule();

        private void Schedule()
        {
            if (_screen == null || !isActiveAndEnabled || !Settings.Enabled || Settings.RaidIcons == RaidIconMode.Off)
                return;
            _pending = true;
            RuntimeComponentScheduler.Register(this);
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            Screens.Remove(this);
            Stop();
            _buttons.Clear();
        }

        private void Stop()
        {
            RuntimeComponentScheduler.Unregister(this);
            _objectives.Reset();
            foreach (var button in _buttons)
                if (button.Input != null && button.Input.gameObject.activeSelf)
                    button.Input.gameObject.SetActive(false);
        }

        internal static void RefreshAll()
        {
            foreach (var screen in Screens)
            {
                if (screen == null || !screen.isActiveAndEnabled) continue;
                if (!Settings.Enabled || Settings.RaidIcons == RaidIconMode.Off) screen.Stop();
                else screen.Schedule();
            }
        }

        public void TickRuntimeComponent()
        {
            float now = Time.unscaledTime;
            if (!_pending && now < _nextCheck) return;
            _nextCheck = now + .2f;
            try
            {
                if (_screen == null || !Settings.Enabled || Settings.RaidIcons == RaidIconMode.Off)
                {
                    Stop();
                    return;
                }
                // Some screens reuse LocationButton.Show and update only their
                // selected time or side. Check these once for the whole screen.
                var side = _screen._chosenSideType;
                var time = _screen._selectedDateTime;
                bool changed = _objectives.Refresh(now);
                if (!_pending && !changed && _side == side && _time == time) return;
                _side = side;
                _time = time;
                _pending = false;
                foreach (var button in _buttons)
                    if (button.Input != null) UpdateButton(button, changed);
            }
            catch (Exception ex)
            {
                _pending = false;
                _nextCheck = now + 1f;
                _objectives.Reset();
                ObjectsPreviewPlugin.WarnOnce("map summary refresh", ex);
            }
        }

        private void UpdateButton(Shortcut button, bool changed)
        {
            var go = button.Input.gameObject;
            try
            {
                var target = RaidObjectives.Resolve(_screen, button.Source);
                changed |= button.Target != target;
                button.Target = target;
                bool visible = RaidObjectives.ShowIcon(Settings.RaidIcons, _objectives.HasObjectives(target));
                if (go.activeSelf != visible) go.SetActive(visible);
                else if (visible && changed) button.Input.RefreshIfVisible();
            }
            catch (Exception ex)
            {
                go.SetActive(false);
                ObjectsPreviewPlugin.WarnOnce("map summary location", ex);
            }
        }

        internal static void Shutdown()
        {
            foreach (var screen in Screens)
            {
                if (screen == null) continue;
                screen.Stop();
                foreach (var button in screen._buttons)
                    if (button.Input != null) Destroy(button.Input.gameObject);
                Destroy(screen);
            }
            Screens.Clear();
        }
    }
}
#endif
