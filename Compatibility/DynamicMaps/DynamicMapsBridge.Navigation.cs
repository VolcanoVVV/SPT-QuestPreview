using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
#if IL2CPP
using Il2CppSystem.Threading.Tasks;
using QuestListItem = EFT.UI.QuestListItemView;
#else
using System.Threading.Tasks;
#endif
using BepInEx.Bootstrap;
using Comfort.Common;
using EFT;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Screens;
using ObjectsPreview.Conditions;
using ObjectsPreview.UI;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static partial class DynamicMapsBridge
    {
        private static string GetCurrentRaidMapInternalName()
        {
            try
            {
                if (!Singleton<GameWorld>.Instantiated || Singleton<GameWorld>.Instance == null)
                {
                    return null;
                }

                Player player = Singleton<GameWorld>.Instance.MainPlayer;
                return player != null ? player.Location : null;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to resolve the current raid map: " + ex.Message);
                return null;
            }
        }

        private static object GetMapScreen()
        {
            if (!Plugins.TryGetValue(PluginId, out BepInEx.PluginInfo info) || info.Instance == null)
            {
                return null;
            }

            FieldInfo mapField = DynamicMapsApi.Field(info.Instance.GetType(), "Map");
            return mapField != null ? mapField.GetValue(info.Instance) : null;
        }

        private static bool IsMapScreenShowing(object mapScreen)
        {
            if (mapScreen == null)
            {
                return false;
            }

            PropertyInfo showingProperty = DynamicMapsApi.Property(mapScreen.GetType(), "IsShowingMapScreen");
            return showingProperty != null && (bool)showingProperty.GetValue(mapScreen, null);
        }

        private static bool TrySwitchToMapTab()
        {
            InventoryScreen[] inventoryScreens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < inventoryScreens.Length; i++)
            {
                InventoryScreen candidate = inventoryScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy)
                {
                    if (TrySwitchToMapTab(candidate))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TrySwitchToMapTab(InventoryScreen activeScreen)
        {
            return TrySwitchToInventoryTab(activeScreen, EInventoryTab.Map);
        }

        private static bool TrySwitchToInventoryTab(
            InventoryScreen activeScreen,
            EInventoryTab targetTabId)
        {
            if (activeScreen == null)
            {
                return false;
            }

#if IL2CPP
            var tabs = activeScreen._tabs;
            if (tabs == null || activeScreen._tabDictionary == null ||
                !activeScreen._tabDictionary.TryGetValue(targetTabId, out var targetTab))
                return false;
#else
            var tabsField = DynamicMapsApi.NativeMember(typeof(InventoryScreen), "_tabs");
            var dictionaryField = DynamicMapsApi.NativeMember(typeof(InventoryScreen), "_tabDictionary");
            object tabs = tabsField != null ? tabsField.GetValue(activeScreen) : null;
            object dictionary = dictionaryField != null ? dictionaryField.GetValue(activeScreen) : null;
            if (tabs == null || dictionary == null)
            {
                return false;
            }

            object targetTab = null;
            var nonGenericDictionary = dictionary as IDictionary;
            if (nonGenericDictionary != null)
            {
                targetTab = nonGenericDictionary[targetTabId];
            }
            else
            {
                PropertyInfo itemProperty = DynamicMapsApi.Property(dictionary.GetType(), "Item");
                targetTab = itemProperty != null
                    ? itemProperty.GetValue(dictionary, new object[] { targetTabId })
                    : null;
            }

#endif
            if (targetTab == null)
            {
                return false;
            }

            return TrySelectInitializedTab(tabs, targetTab);
        }

        internal static bool TrySelectInitializedTab(object tabs, object targetTab)
        {
            if (tabs == null || targetTab == null)
            {
                return false;
            }

            Type tabType = typeof(InventoryScreen).Assembly.GetType("Tab");
            if (tabType == null)
            {
                return false;
            }

            var selectedTabField = DynamicMapsApi.NativeMember(tabs.GetType(), "_selectedTab");
            var changingSelectionField = DynamicMapsApi.NativeMember(tabs.GetType(), "_isChangingSelection");
            var tabSelectedField = DynamicMapsApi.NativeMember(tabType, "_selected");
            var controllerField = DynamicMapsApi.NativeMember(tabType, "Controller");

            object selectedTab = selectedTabField != null
                ? selectedTabField.GetValue(tabs)
                : null;
            bool isChangingSelection = changingSelectionField != null &&
                (bool)changingSelectionField.GetValue(tabs);
            bool selectedTabIsShown = selectedTab != null &&
                tabSelectedField != null &&
                (bool)tabSelectedField.GetValue(selectedTab);
            bool targetControllerIsReady = controllerField != null &&
                controllerField.GetValue(targetTab) != null;

            // InventoryScreen initializes its tabs over multiple frames. Switching before the
            // initial tab is fully shown lets its delayed Gear.Show race with Map.Show, leaving
            // both controllers visible. Wait until that initialization has settled first.
            if (isChangingSelection || !selectedTabIsShown || !targetControllerIsReady)
            {
                return false;
            }

            if (ReferenceEquals(selectedTab, targetTab))
            {
                return true;
            }

            // Call the tab controller's navigation entry point directly. This is the method
            // used after a genuine click; it awaits TryHide() before selecting the new tab.
            MethodInfo selectionChanged = DynamicMapsApi.Method(
                tabs.GetType(),
                "SelectionChangedHandler",
                new[] { tabType, typeof(bool) });
            if (selectionChanged == null)
            {
                return false;
            }

            selectionChanged.Invoke(tabs, new[] { targetTab, (object)true });
            return true;
        }

        private static Task<bool> TryCloseTraderScreenToRoot()
        {
            return TryCloseScreenToRoot(EEftScreenType.Trader, EEftScreenType.Traders);
        }

        internal static Task<bool> TryCloseScreenToRoot(params EEftScreenType[] screenTypes)
        {
            try
            {
                EftScreenManager manager = EftScreenManager.Instance;
                IBaseScreenController<EEftScreenType> current = manager != null
                    ? manager.CurrentBaseScreenController
                    : null;
                if (current == null || screenTypes == null)
                {
                    return null;
                }

                for (int i = 0; i < screenTypes.Length; i++)
                {
                    if (current.ScreenType == screenTypes[i])
                    {
                        return manager.TryReturnToRootScreen();
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to close the current screen before navigation: " + ex);
            }

            return null;
        }

        private static bool TryRequestInventoryScreen()
        {
            return TryRequestMenuScreen(EMenuType.Player);
        }

        internal static bool TryRequestMenuScreen(EMenuType menuType)
        {
            try
            {
                MenuTaskBar[] taskBars = Resources.FindObjectsOfTypeAll<MenuTaskBar>();
                for (int i = 0; i < taskBars.Length; i++)
                {
                    MenuTaskBar taskBar = taskBars[i];
                    if (taskBar == null ||
                        taskBar.gameObject == null ||
                        !taskBar.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    // This delegate is the task bar's actual top-level navigation request.
                    // Calling it directly avoids manufacturing a UI click or toggle change.
#if IL2CPP
                    var pressed = taskBar.OnTaskBarButtonPressedField;
#else
                    var pressedField = DynamicMapsApi.NativeMember(typeof(MenuTaskBar), "OnTaskBarButtonPressed");
                    var pressed = pressedField != null
                        ? pressedField.GetValue(taskBar) as Action<EMenuType, bool>
                        : null;
#endif
                    if (pressed != null)
                    {
                        pressed.Invoke(menuType, true);
                        ObjectsPreviewPlugin.LogDebug("Requested menu screen through the task-bar navigation event: " + menuType);
                        return true;
                    }

                    // Compatibility fallback for versions where the private navigation
                    // delegate has changed but the original task-bar toggle still exists.
#if IL2CPP
                    taskBar._toggleButtons.TryGetValue(menuType, out var toggle);
#else
                    var togglesField = DynamicMapsApi.NativeMember(typeof(MenuTaskBar), "_toggleButtons");
                    object toggles = togglesField != null ? togglesField.GetValue(taskBar) : null;
                    var dictionary = toggles as IDictionary;
                    object toggleObject = dictionary != null ? dictionary[menuType] : null;
                    var toggle = toggleObject as UnityEngine.UI.Toggle;
#endif
                    if (toggle != null && !toggle.isOn)
                    {
                        toggle.isOn = true;
                        ObjectsPreviewPlugin.LogDebug("Requested menu screen through the task-bar toggle fallback: " + menuType);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to request a screen from MenuTaskBar: " + ex);
            }

            ObjectsPreviewPlugin.LogWarning("No active MenuTaskBar navigation action was found for " + menuType + ".");
            return false;
        }

        internal static void CaptureReturnDestination(Quest quest)
        {
            RemoveReturnButton();
            _returnDestination = ReturnDestination.None;
            _returnQuest = quest;
            _returnTrader = null;
            _returnInProgress = false;

            TraderScreensGroup[] traderScreens = Resources.FindObjectsOfTypeAll<TraderScreensGroup>();
            for (int i = 0; i < traderScreens.Length; i++)
            {
                TraderScreensGroup candidate = traderScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy &&
                    candidate._questsScreen != null &&
                    candidate._questsScreen.gameObject.activeInHierarchy)
                {
                    _returnDestination = ReturnDestination.TraderTasks;
                    _returnTrader = candidate.Trader;
                    return;
                }
            }

            InventoryScreen[] inventoryScreens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < inventoryScreens.Length; i++)
            {
                InventoryScreen candidate = inventoryScreens[i];
                if (candidate != null &&
                    candidate.gameObject != null &&
                    candidate.gameObject.activeInHierarchy &&
                    candidate._tasksScreen != null &&
                    candidate._tasksScreen.gameObject.activeInHierarchy)
                {
                    _returnDestination = ReturnDestination.PlayerTasks;
                    return;
                }
            }
        }

        internal static void RefreshLanguage()
        {
            try
            {
                if (_returnButtonObject != null)
                    SetReturnLabel(_returnButtonObject.GetComponent<DefaultUIButton>(),
                        _returnButtonObject.GetComponent<MapReturnButtonLifetime>() != null);
                if (_areaCycleButtonObject != null && _activeAreaOverlaySession != null)
                    SetCycleLabel(_areaCycleButtonObject.GetComponent<DefaultUIButton>());
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Map label refresh: " + ex.Message);
            }
        }

        // Only the cloned controls belong to this row. Never join or resize the native tab strip.
        private sealed class MapButtonLayout
        {
            internal const int FontSize = 20;
            private const float Width = 210f;
            private const float Height = 40f;
            private const float Gap = 10f;
            private readonly RectTransform _source, _host, _button;
            private readonly bool _cycle;

            internal MapButtonLayout(DefaultUIButton source, GameObject clone, bool cycle)
            {
                _source = source.GetComponent<RectTransform>();
                _button = clone.GetComponent<RectTransform>();
                _host = clone.transform.parent.GetComponent<RectTransform>();
                _cycle = cycle;
                var layout = clone.GetComponent<UnityEngine.UI.LayoutElement>() ??
                    clone.AddComponent<UnityEngine.UI.LayoutElement>();
                layout.ignoreLayout = true;
                _button.anchorMin = _button.anchorMax = _button.pivot = Vector2.one;
                _button.localScale = Vector3.one;
                _button.sizeDelta = new Vector2(Width, Height);
                Refresh();
            }

            // Coordinates relative to the inventory's top right. In a narrow viewport
            // put the second action below the first, never back onto the native row.
            internal static (float X, float Y) Position(float hostWidth, float backRight, float backBottom, bool cycle)
            {
                float x = Math.Min(-Gap, Math.Max(Width + Gap - hostWidth, backRight));
                float y = Math.Min(-Height, backBottom) - Gap;
                if (cycle)
                {
                    if (hostWidth + x >= 2 * (Width + Gap)) x -= Width + Gap;
                    else y -= Height + Gap;
                }
                return (x, y);
            }

            internal void Refresh()
            {
                if (_source == null || _host == null || _button == null) return;
                var back = _source.rect;
                var bounds = _host.rect;
                var corner = _host.InverseTransformPoint(_source.TransformPoint(new Vector3(back.xMax, back.yMin, 0f)));
                var pos = Position(bounds.width, corner.x - bounds.xMax, corner.y - bounds.yMax, _cycle);
                var target = new Vector2(pos.X, pos.Y);
                if (_button.anchoredPosition != target) _button.anchoredPosition = target;
            }
        }

        private static void SetReturnLabel(DefaultUIButton button, bool onMap = true)
        {
            if (button == null) return;
            button.SetRawText(UiText.BackToQuest, onMap ? MapButtonLayout.FontSize : (button.HeaderSize > 0 ? button.HeaderSize : 24));
            button.SetTooltips(UiText.ReturnHint, string.Empty);
        }

        private static void EnsureReturnButton()
        {
            if (_returnDestination == ReturnDestination.None || _returnButtonObject != null)
            {
                return;
            }

            InventoryScreen screen = FindActiveInventoryScreen();
            DefaultUIButton source = screen != null ? screen._backButton : null;
            if (source == null || source.transform.parent == null)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to create the map return button: InventoryScreen back button was not found.");
                return;
            }

            GameObject clone = null;
            try
            {
                clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    screen.transform,
                    false);
                clone.name = "ObjectsPreview.ReturnToQuest";

                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }

                button.OnClick.RemoveAllListeners();
                SetReturnLabel(button);
                button.OnClick.AddListener(ReturnToCapturedQuest);

                var layout = new MapButtonLayout(source, clone, false);
                clone.AddComponent<MapReturnButtonLifetime>().Configure(layout);
                clone.SetActive(true);
                CacheReturnButtonTabState(screen);
                _returnButtonObject = clone;
            }
            catch (Exception ex)
            {
                if (clone != null) UnityEngine.Object.Destroy(clone);
                ObjectsPreviewPlugin.LogWarning("Unable to create the map return button: " + ex);
            }
        }

        internal static void EnsureExternalReturnButton(
            DefaultUIButton source,
            GameObject destinationRoot)
        {
            if (_returnDestination == ReturnDestination.None || source == null ||
                source.transform.parent == null || destinationRoot == null)
            {
                return;
            }
            RemoveReturnButton();
            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(
                    source.gameObject,
                    source.transform.parent,
                    false);
                clone.name = "ObjectsPreview.ReturnToQuest.External";
                DefaultUIButton button = clone.GetComponent<DefaultUIButton>();
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    return;
                }
                button.OnClick.RemoveAllListeners();
                SetReturnLabel(button, false);
                button.OnClick.AddListener(ReturnToCapturedQuest);

                RectTransform sourceRect = source.transform as RectTransform;
                RectTransform returnRect = clone.transform as RectTransform;
                if (sourceRect != null && returnRect != null)
                {
                    float offset = Mathf.Max(150f, sourceRect.rect.width + 24f);
                    returnRect.anchoredPosition =
                        sourceRect.anchoredPosition + new Vector2(-offset, 0f);
                }
                clone.AddComponent<ExternalReturnButtonLifetime>().Configure(destinationRoot);
                clone.SetActive(true);
                _returnButtonObject = clone;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning(
                    "Unable to create the external return button: " + ex);
            }
        }

        internal static void ReturnToCapturedQuest()
        {
            if (_returnInProgress || _returnDestination == ReturnDestination.None || ObjectsPreviewPlugin.Instance == null)
            {
                return;
            }

            _returnInProgress = true;
            RemoveReturnButton();
            ObjectsPreviewPlugin.Instance.StartCoroutine(ReturnToCapturedQuestCoroutine());
        }

        private static IEnumerator ReturnToCapturedQuestCoroutine()
        {
            ReturnDestination destination = _returnDestination;
            Quest quest = _returnQuest;
            Trader trader = _returnTrader;
            bool taskPageOpened = false;

            if (destination == ReturnDestination.PlayerTasks)
            {
                if (FindActiveInventoryScreen() == null)
                {
                    Task<bool> targetScreenClose = TryCloseScreenToRoot(
                        EEftScreenType.Hideout,
                        EEftScreenType.Trader,
                        EEftScreenType.Traders);
                    if (targetScreenClose != null)
                    {
                        for (int frame = 0; frame < 90 && !targetScreenClose.IsCompleted; frame++)
                        {
                            yield return null;
                        }
                    }
                    TryRequestMenuScreen(EMenuType.Player);
                }

                for (int frame = 0; frame < 120; frame++)
                {
                    InventoryScreen screen = FindActiveInventoryScreen();
                    if (screen != null && TrySwitchToInventoryTab(screen, QuestTab))
                    {
                        taskPageOpened = true;
                        break;
                    }

                    yield return null;
                }

                if (taskPageOpened && quest != null)
                {
                    for (int frame = 0; frame < 90; frame++)
                    {
                        if (TryRestorePlayerQuest(quest))
                        {
                            break;
                        }

                        yield return null;
                    }
                }
            }
            else if (destination == ReturnDestination.TraderTasks)
            {
                // Close the inventory/map screen back to the root first; otherwise the
                // trader screen opens with the map screen as its previous screen and the
                // trader screen's own back button would return to the map instead of the
                // main menu.
                Task<bool> mapScreenClose = TryCloseScreenToRoot(
                    EEftScreenType.Inventory,
                    EEftScreenType.Hideout,
                    EEftScreenType.Trader,
                    EEftScreenType.Traders);
                if (mapScreenClose != null)
                {
                    for (int frame = 0; frame < 90 && !mapScreenClose.IsCompleted; frame++)
                    {
                        yield return null;
                    }
                }

                if (TryRequestMenuScreen(EMenuType.Trade))
                {
                    TraderScreensGroup traderScreen = null;
                    bool traderPrepared = false;
                    for (int frame = 0; frame < 150; frame++)
                    {
                        traderScreen = FindActiveTraderScreen();
                        if (traderScreen != null)
                        {
                            if (!traderPrepared)
                            {
                                if (trader != null && !ReferenceEquals(traderScreen.Trader, trader))
                                {
                                    traderScreen.SelectTrader(trader);
                                }

                                traderPrepared = true;
                            }

                            var tabsField = DynamicMapsApi.NativeMember(typeof(TraderScreensGroup), "_tabsHeader");
                            object tabs = tabsField != null ? tabsField.GetValue(traderScreen) : null;
                            if (TrySelectInitializedTab(tabs, traderScreen._tasksTab))
                            {
                                taskPageOpened = true;
                                break;
                            }
                        }

                        yield return null;
                    }

                    if (taskPageOpened && quest != null)
                    {
                        for (int frame = 0; frame < 120; frame++)
                        {
                            if (TryRestoreTraderQuest(traderScreen, quest))
                            {
                                break;
                            }

                            yield return null;
                        }
                    }
                }
            }

            if (!taskPageOpened)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to return from Dynamic Maps to the captured task page.");
            }

            ClearReturnSession();
        }

        internal static InventoryScreen FindActiveInventoryScreen()
        {
            InventoryScreen[] screens = Resources.FindObjectsOfTypeAll<InventoryScreen>();
            for (int i = 0; i < screens.Length; i++)
            {
                InventoryScreen screen = screens[i];
                if (screen != null && screen.gameObject != null && screen.gameObject.activeInHierarchy)
                {
                    return screen;
                }
            }

            return null;
        }

        internal static TraderScreensGroup FindActiveTraderScreen()
        {
            TraderScreensGroup[] screens = Resources.FindObjectsOfTypeAll<TraderScreensGroup>();
            for (int i = 0; i < screens.Length; i++)
            {
                TraderScreensGroup screen = screens[i];
                if (screen != null && screen.gameObject != null && screen.gameObject.activeInHierarchy)
                {
                    return screen;
                }
            }

            return null;
        }

        private static bool TryRestoreTraderQuest(TraderScreensGroup traderScreen, Quest quest)
        {
            if (traderScreen == null || quest == null || traderScreen._questsScreen == null ||
                !traderScreen._questsScreen.gameObject.activeInHierarchy)
            {
                return false;
            }

            QuestListItem[] items = Resources.FindObjectsOfTypeAll<QuestListItem>();
            for (int i = 0; i < items.Length; i++)
            {
                QuestListItem item = items[i];
                if (item != null && item.gameObject.activeInHierarchy &&
                    item.transform.IsChildOf(traderScreen.transform) &&
                    item.Quest != null && string.Equals(item.Quest.Id, quest.Id, StringComparison.Ordinal))
                {
                    traderScreen._questsScreen._questsListView.OnQuestSelected(item);
                    return true;
                }
            }

            return false;
        }

        private static bool TryRestorePlayerQuest(Quest quest)
        {
#if IL2CPP
            if (quest is MainQuest story)
            {
                var screen = FindActiveInventoryScreen();
                var tasksScreen = screen != null ? screen._tasksScreen : null;
                if (tasksScreen == null || !tasksScreen.gameObject.activeInHierarchy) return false;
                var tab = tasksScreen._mainQuestView;
                if (tab == null) return true;
                if (!tab.gameObject.activeSelf) tasksScreen.ShowMainQuests(true);
                if (story.Chapter != null && tab._selectedChapter != story.Chapter) tab.SelectChapter(story.Chapter);
                return true;
            }
#endif
            NotesTask[] tasks = Resources.FindObjectsOfTypeAll<NotesTask>();
            var questField = DynamicMapsApi.NativeMember(typeof(NotesTask), "_quest");
            for (int i = 0; i < tasks.Length; i++)
            {
                NotesTask task = tasks[i];
                Quest taskQuest = task != null && questField != null
                    ? questField.GetValue(task) as Quest
                    : null;
                if (task != null && task.gameObject.activeInHierarchy && taskQuest != null &&
                    string.Equals(taskQuest.Id, quest.Id, StringComparison.Ordinal))
                {
                    task.OpenTask();
                    return true;
                }
            }

            return false;
        }

        private static void CacheReturnButtonTabState(InventoryScreen screen)
        {
            _returnButtonTabs = null;
            _returnButtonMapTab = null;
            _returnButtonSelectedTabField = null;
            if (screen == null)
            {
                return;
            }

            try
            {
                var tabsField = DynamicMapsApi.NativeMember(typeof(InventoryScreen), "_tabs");
                _returnButtonTabs = tabsField != null ? tabsField.GetValue(screen) : null;
#if IL2CPP
                if (screen._tabDictionary.TryGetValue(EInventoryTab.Map, out var mapTab))
                    _returnButtonMapTab = mapTab;
#else
                var dictionaryField = DynamicMapsApi.NativeMember(typeof(InventoryScreen), "_tabDictionary");
                var dictionary = dictionaryField != null
                    ? dictionaryField.GetValue(screen) as IDictionary
                    : null;
                if (dictionary != null && dictionary.Contains(EInventoryTab.Map))
                {
                    _returnButtonMapTab = dictionary[EInventoryTab.Map];
                }

#endif
                _returnButtonSelectedTabField = _returnButtonTabs != null
                    ? DynamicMapsApi.NativeMember(_returnButtonTabs.GetType(), "_selectedTab")
                    : null;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to cache the map tab state for the return button: " + ex.Message);
            }
        }

        internal static bool IsReturnButtonValid(GameObject buttonObject)
        {
            if (buttonObject == null ||
                !ReferenceEquals(_returnButtonObject, buttonObject) ||
                _returnDestination == ReturnDestination.None ||
                _returnInProgress)
            {
                return false;
            }

            // This runs every frame while the button is visible. It must stay cheap:
            // the button lives inside the inventory screen hierarchy, so comparing the
            // cached map tab with the cached tab group is enough. Do NOT reintroduce
            // Resources.FindObjectsOfTypeAll here; it scans the whole raid scene and
            // stalls the map screen.
            if (_returnButtonTabs == null || _returnButtonMapTab == null || _returnButtonSelectedTabField == null)
            {
                return true;
            }

            try
            {
                return ReferenceEquals(
                    _returnButtonSelectedTabField.GetValue(_returnButtonTabs),
                    _returnButtonMapTab);
            }
            catch (Exception)
            {
                return true;
            }
        }

        internal static void NotifyReturnButtonDestroyed(GameObject buttonObject)
        {
            if (ReferenceEquals(_returnButtonObject, buttonObject))
            {
                _returnButtonObject = null;
            }
        }

        private static void RemoveReturnButton()
        {
            _returnButtonTabs = null;
            _returnButtonMapTab = null;
            _returnButtonSelectedTabField = null;
            if (_returnButtonObject != null)
            {
                GameObject oldButton = _returnButtonObject;
                _returnButtonObject = null;
                UnityEngine.Object.Destroy(oldButton);
            }
        }

        private static void ClearReturnSession()
        {
            TryRemoveTemporaryMarker();
            TryRemoveTemporaryAreaOverlay();
            RemoveReturnButton();
            _returnDestination = ReturnDestination.None;
            _returnQuest = null;
            _returnTrader = null;
            _returnInProgress = false;
        }

        private static object GetMapView(object mapScreen)
        {
            PropertyInfo mapViewProperty = DynamicMapsApi.Property(mapScreen.GetType(), "MapView");
            return mapViewProperty != null ? mapViewProperty.GetValue(mapScreen, null) : null;
        }

        private static bool TrySelectMap(
            object mapScreen,
            object mapView,
            IList<string> mapInternalNames)
        {
            if (mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            PropertyInfo currentMapProperty = DynamicMapsApi.Property(mapView.GetType(), "CurrentMapDef");
            object currentMap = currentMapProperty != null ? currentMapProperty.GetValue(mapView, null) : null;
            if (MapMatches(currentMap, mapInternalNames))
            {
                return true;
            }

            IEnumerable mapDefs = DynamicMapsApi.Definitions(mapScreen, Time.frameCount);
            if (mapDefs == null)
            {
                return false;
            }

            foreach (object mapDef in mapDefs)
            {
                if (!MapMatches(mapDef, mapInternalNames))
                {
                    continue;
                }

                MethodInfo changeMap = DynamicMapsApi.Method(mapScreen.GetType(), "ChangeMap", new[] { mapDef.GetType() });
                changeMap?.Invoke(mapScreen, new[] { mapDef });
                return changeMap != null;
            }

            return false;
        }

        private static bool MapMatches(object mapDef, IList<string> mapInternalNames)
        {
            if (mapDef == null)
            {
                return false;
            }

            PropertyInfo namesProperty = DynamicMapsApi.Property(mapDef.GetType(), "MapInternalNames");
            IEnumerable names = namesProperty != null ? namesProperty.GetValue(mapDef, null) as IEnumerable : null;
            if (names == null)
            {
                return false;
            }

            foreach (object value in names)
            {
                string mapName = value as string;
                for (int i = 0; i < mapInternalNames.Count; i++)
                {
                    if (MapNameCatalog.Equivalent(mapName, mapInternalNames[i]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private sealed class MapReturnButtonLifetime : MonoBehaviour, IRuntimeComponentTick
        {
            private MapButtonLayout _layout;
            internal void Configure(MapButtonLayout layout) => _layout = layout;
#if IL2CPP
            public MapReturnButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private void OnEnable() => RuntimeComponentScheduler.Register(this);

            private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

            public void TickRuntimeComponent()
            {
                if (!IsReturnButtonValid(gameObject))
                {
                    UnityEngine.Object.Destroy(gameObject);
                    return;
                }
                _layout?.Refresh();
            }

            private void OnDestroy()
            {
                NotifyReturnButtonDestroyed(gameObject);
            }
        }

        private sealed class ExternalReturnButtonLifetime : MonoBehaviour, IRuntimeComponentTick
        {
#if IL2CPP
            public ExternalReturnButtonLifetime(System.IntPtr pointer) : base(pointer) { }
#endif
            private GameObject _destinationRoot;

            internal void Configure(GameObject destinationRoot)
            {
                _destinationRoot = destinationRoot;
            }

            private void OnEnable() => RuntimeComponentScheduler.Register(this);

            private void OnDisable() => RuntimeComponentScheduler.Unregister(this);

            public void TickRuntimeComponent()
            {
                if (_destinationRoot == null || !_destinationRoot.activeInHierarchy ||
                    _returnDestination == ReturnDestination.None)
                {
                    UnityEngine.Object.Destroy(gameObject);
                }
            }

            private void OnDestroy()
            {
                NotifyReturnButtonDestroyed(gameObject);
            }
        }
    }
}
