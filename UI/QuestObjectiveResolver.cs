using System;
using System.Linq;
using EFT;
using EFT.Quests;
using ObjectsPreview.Models;
using UnityEngine;

namespace ObjectsPreview.UI
{
    internal sealed class QuestObjectiveState
    {
        internal string QuestName;
        internal string TraderId;
        internal string TraderName;
        internal string CurrentStatus;
        internal bool CurrentStatusAvailable;
        internal bool IsSatisfied;
        internal Sprite QuestSprite;
    }

    internal static class QuestObjectiveResolver
    {
        internal static QuestObjectiveState Resolve(
            QuestObjectivePreview preview,
            QuestController questController,
            string description)
        {
            var state = new QuestObjectiveState
            {
                QuestName = preview != null ? preview.TargetQuestId : string.Empty,
                TraderName = UiText.Unknown,
                CurrentStatus = UiText.NotLoaded
            };
            if (preview == null || string.IsNullOrEmpty(preview.TargetQuestId))
            {
                return state;
            }

            try
            {
                Quest targetQuest = questController != null && questController.Quests != null
                    ? questController.Quests.FirstOrDefault(value =>
                        value != null &&
                        string.Equals(
                            value.Id,
                            preview.TargetQuestId,
                            StringComparison.OrdinalIgnoreCase))
                    : null;
                QuestTemplate template = targetQuest != null
                    ? targetQuest.Template
                    : ConditionalTemplatesStorage.Instance.GetAllQuestTemplates()
                        .FirstOrDefault(value =>
                            value != null &&
                            string.Equals(
                                value.Id,
                                preview.TargetQuestId,
                                StringComparison.OrdinalIgnoreCase));

                state.QuestName = template != null
                    ? SafeValue(template.Name, preview.TargetQuestId)
                    : SafeLocalize(preview.TargetQuestId + " name", preview.TargetQuestId);
                state.TraderId = template != null ? template.TraderId : string.Empty;
                state.QuestSprite = template != null ? template.Sprite : null;

                if (!string.IsNullOrEmpty(state.TraderId))
                {
                    var traderPreview = new ProgressObjectivePreview
                    {
                        Kind = ProgressObjectiveKind.TraderStanding,
                        TargetId = state.TraderId
                    };
                    if (ProgressObjectiveResolver.TryGetCurrent(
                        traderPreview,
                        out double ignored,
                        out string traderName))
                    {
                        state.TraderName = traderName;
                    }
                    else
                    {
                        state.TraderName = state.TraderId;
                    }
                }
                if (targetQuest != null)
                {
                    string status = targetQuest.QuestStatus.ToString();
                    state.CurrentStatus = LocalizeStatus(status);
                    state.CurrentStatusAvailable = true;
                    state.IsSatisfied = preview.RequiredStatuses.Any(required =>
                        string.Equals(required, status, StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve linked quest objective: " + ex.Message);
            }
            if (string.IsNullOrEmpty(state.TraderId) &&
                ProgressObjectiveResolver.TryResolveTraderFromDescription(
                    description,
                    out string inferredTraderId,
                    out string inferredTraderName))
            {
                // Some third-party prerequisite conditions reference a removed
                // or framework-private quest template. Infer the publisher from
                // the loaded trader catalogue and localized objective text rather
                // than maintaining trader/task-specific mappings.
                state.TraderId = inferredTraderId;
                state.TraderName = inferredTraderName;
            }
            return state;
        }

        internal static string BuildRequiredStatusText(QuestObjectivePreview preview)
        {
            if (preview == null || preview.RequiredStatuses.Count == 0)
            {
                return UiText.AnyStatus;
            }
            return string.Join(
                " / ",
                preview.RequiredStatuses
                    .Select(LocalizeStatus)
                    .Distinct()
                    .ToArray());
        }

        internal static string BuildConstraintExplanation(QuestObjectivePreview preview)
        {
            if (preview == null || preview.RequiredStatuses.Count == 0)
            {
                return string.Empty;
            }

            bool onlyStarted = preview.RequiredStatuses.All(status =>
                string.Equals(status, "Started", StringComparison.OrdinalIgnoreCase));
            return onlyStarted
                ? UiText.Maintain
                : string.Empty;
        }

        internal static ProgressObjectivePreview CreateTraderPreview(
            QuestObjectiveState state)
        {
            return state != null && !string.IsNullOrEmpty(state.TraderId)
                ? new ProgressObjectivePreview
                {
                    Kind = ProgressObjectiveKind.TraderStanding,
                    TargetId = state.TraderId
                }
                : null;
        }

        internal static string LocalizeStatus(string status)
        {
            switch (status)
            {
                case "Locked": return UiText.Locked;
                case "AvailableForStart": return UiText.Available;
                case "Started": return UiText.Started;
                case "AvailableForFinish": return UiText.ReadyToFinish;
                case "Success": return UiText.Completed;
                case "Fail": return UiText.Failed;
                case "FailRestartable": return UiText.Restartable;
                case "MarkedAsFailed": return UiText.MarkedFailed;
                case "Expired": return UiText.Expired;
                case "AvailableAfter": return UiText.Pending;
                default: return string.IsNullOrEmpty(status) ? UiText.Unknown : status;
            }
        }

        private static string SafeLocalize(string key, string fallback)
        {
            try
            {
                string localized = key.Localized(null);
                return SafeValue(localized, fallback);
            }
            catch
            {
                return fallback;
            }
        }

        private static string SafeValue(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) || value.EndsWith(" name", StringComparison.Ordinal)
                ? fallback
                : value;
        }
    }
}
