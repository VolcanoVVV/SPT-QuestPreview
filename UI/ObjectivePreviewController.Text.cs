using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Quests;
using EFT.UI;
using EFT.UI.DragAndDrop;
using ObjectsPreview.Conditions;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    internal sealed partial class ObjectivePreviewController
    {
        private TooltipContent BuildComposedTooltip(TooltipContent content) =>
            ObjectiveModules.Compose(_model, content);

        internal static string SafeLocalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            try
            {
                string localized = value.Localized(null);
                return string.IsNullOrEmpty(localized) ? value : localized;
            }
            catch
            {
                return value;
            }
        }

        private void ShowCurrentTooltip()
        {
            if (_input != null)
            {
                _input.ShowTooltip();
            }
        }

        private void ShowMessageTooltip(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            RectTransform anchor = _hostIcon != null
                ? _hostIcon.rectTransform
                : (_view != null ? _view.transform as RectTransform : null);
            if (anchor != null)
            {
                UnifiedObjectiveTooltip.Show(
                    new TooltipContent(UiText.Hint).Add(30, TooltipGlyph.Notes, message),
                    anchor,
                    _view != null ? _description : null);
                return;
            }

            if (ItemUiContext.Instance != null && ItemUiContext.Instance.Tooltip != null)
            {
                ItemUiContext.Instance.Tooltip.Show(message, null, 0f, null);
            }
        }
    }
}
