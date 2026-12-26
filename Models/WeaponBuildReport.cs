using System;
using System.Collections.Generic;
using System.Text;

namespace ObjectsPreview.Models
{
    internal enum WeaponBuildIssueKind
    {
        CreationFailed,
        NoCompatibleSlot,
        RequiredPartConflict,
        InstallationRejected
    }

    internal sealed class WeaponBuildIssue
    {
        internal string TemplateId;
        internal WeaponBuildIssueKind Kind;
    }

    internal sealed class WeaponBuildReport
    {
        internal int RequiredCount;
        internal int InstalledCount;
        internal readonly List<string> Adapters = new List<string>();
        internal string Failure;
        internal readonly List<WeaponBuildIssue> Issues = new List<WeaponBuildIssue>();

        internal string Format(Func<string, string> localize)
        {
            if (!string.IsNullOrEmpty(Failure))
            {
                return UiText.PreviewError + Failure + UiText.DefaultPreview;
            }
            var text = new StringBuilder();
            text.Append(UiText.PreviewParts).Append(InstalledCount).Append('/').Append(RequiredCount);
            foreach (string id in Adapters)
                text.Append(UiText.Adapter).Append(localize?.Invoke(id) ?? id);
            if (Issues.Count > 0)
            {
                text.Append(UiText.NotInstalled);
                foreach (WeaponBuildIssue issue in Issues)
                {
                    string name = localize != null ? localize(issue.TemplateId) : issue.TemplateId;
                    text.Append("\n• ").Append(string.IsNullOrEmpty(name) ? issue.TemplateId : name)
                        .Append(UiText.Colon).Append(DescribeIssue(issue.Kind));
                }
            }
            text.Append(UiText.BuildNote);
            return text.ToString();
        }

        private static string DescribeIssue(WeaponBuildIssueKind kind)
        {
            switch (kind)
            {
                case WeaponBuildIssueKind.CreationFailed:
                    return UiText.PartError;
                case WeaponBuildIssueKind.RequiredPartConflict:
                    return UiText.Occupied;
                case WeaponBuildIssueKind.InstallationRejected:
                    return UiText.Rejected;
                default:
                    return UiText.NoSlot;
            }
        }
    }
}
