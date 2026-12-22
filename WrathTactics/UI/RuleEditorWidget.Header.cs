using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WrathTactics.Localization;
using WrathTactics.Models;

namespace WrathTactics.UI {
    public partial class RuleEditorWidget {
        void CreateHeader(Transform parent, TacticsRule linkedPreset) {
            bool isLinked = linkedPreset != null;
            // Pack origin wins over the generic linked tint so a character running several
            // packs can tell at a glance which rules belong together. A dangling PackId
            // (pack deleted) resolves to null and falls back to the normal band.
            var pack = Engine.PackRegistry.Get(rule.PackId);
            var style = isLinked ? BandStyle.Blue : BandStyle.Mauve;
            Color? tint = pack != null ? Theme.PackBandTint(pack.ColorIndex) : (Color?)null;
            var header = Widgets.BandRow(parent, "Header", style, Theme.HeaderHeight, tint);

            // [chevron] [dot] [N. name (flex)] [origin] [copy] [export] [preset?] [^] [v] [delete]
            if (isLinked) {
                // Nothing to unfold (the body lives in the preset); keeps the dots in one column.
                var (gap, _g) = UIHelpers.Create("NoFold", header.transform);
                Widgets.InRow(gap, Theme.IconMedium, 0f);
            } else {
                Widgets.IconButton(header.transform, "Fold", IsCollapsed ? Icon.ChevronRight : Icon.Chevron,
                    Theme.IconMedium, () => SetCollapsed(!IsCollapsed), Theme.Ink);
            }
            enabledDot = Widgets.ToggleDot(header.transform, "EnableBtn", rule.Enabled, () => {
                rule.Enabled = !rule.Enabled;
                Widgets.SetToggleDot(enabledDot, rule.Enabled);
                PersistEdit();
            });
            TooltipTrigger.Attach(enabledDot, () => rule.Enabled ? "button.on".i18n() : "button.off".i18n(), () => "help.button.enable".i18n());

            string displayName = isLinked
                ? string.Format("linked.name_format".i18n(), linkedPreset.Name)
                : $"{index + 1}. {rule.Name}";
            var nameInput = UIHelpers.CreateTMPInputFieldInRow(header, "NameInput", 200f, 1f, displayName, 18f);
            nameInput.interactable = !isLinked;  // linked: name comes from preset, not editable here
            if (!isLinked) {
                nameInput.onEndEdit.AddListener(v => {
                    string prefix = $"{index + 1}. ";
                    rule.Name = v.StartsWith(prefix) ? v.Substring(prefix.Length) : v;
                    PersistEdit();
                });
            }

            // No new locale keys: pack origin reuses the "Packs:" row label, linked origin the badge text.
            string origin = pack != null ? $"{"pack.row_label".i18n().TrimEnd(':', ' ')}: {pack.Name}"
                : isLinked ? string.Format("linked.badge".i18n(), linkedPreset.Name)
                : null;
            if (origin != null) {
                var (o, _) = UIHelpers.Create("Origin", header.transform);
                Widgets.InRow(o, 240f, 0f);
                Widgets.BandLabel(o, origin, 13f, TextAlignmentOptions.MidlineRight, italic: true);
            }

            var copyLink = Widgets.InlineLink(header.transform, "Copy", "button.copy".i18n(), () => CloneRule(), onBand: true, fontSize: 13f);
            TooltipTrigger.Attach(copyLink, "button.copy".i18n(), "help.button.copy");
            // Export (clipboard) — wraps the resolved rule in a 1-element JSON array
            var exportLink = Widgets.InlineLink(header.transform, "Export", "button.export".i18n(), () => ExportRuleToClipboard(), onBand: true, fontSize: 13f);
            TooltipTrigger.Attach(exportLink, "button.export".i18n(), "help.button.export");
            // Promote to preset — only for unlinked character rules
            bool canPromote = !isLinked && !string.IsNullOrEmpty(unitId);
            if (canPromote) {
                var promoteLink = Widgets.InlineLink(header.transform, "Promote", "button.promote_to_preset".i18n(), () => PromoteToPreset(), onBand: true, fontSize: 13f);
                TooltipTrigger.Attach(promoteLink, "button.promote_to_preset".i18n(), "help.button.promote");
            }

            // IconMedium: the 21 px arrows were hard to hit with the Deck trackpad (2026-10-06).
            var upBtn = Widgets.IconButton(header.transform, "Up", Icon.ArrowUp, Theme.IconMedium, () => MoveRule(-1), Theme.Ink);
            TooltipTrigger.Attach(upBtn, null, "help.button.move");
            var downBtn = Widgets.IconButton(header.transform, "Down", Icon.ArrowDown, Theme.IconMedium, () => MoveRule(1), Theme.Ink);
            TooltipTrigger.Attach(downBtn, null, "help.button.move");
            Widgets.IconButton(header.transform, "Del", Icon.Delete, Theme.IconMedium, () => DeleteRule());
        }

        /// <summary>
        /// Display name for a stored ability key (spell / ability / activatable / item), or a
        /// shortened GUID when the blueprint cannot be resolved (mod removed, corrupt key).
        /// A bare GUID told the player nothing about what the linked rule casts.
        /// </summary>
        static string DescribeAbility(string abilityKey) {
            if (string.IsNullOrEmpty(abilityKey)) return "";
            var parsed = SpellDropdownProvider.ParseKey(abilityKey);
            var guid = string.IsNullOrEmpty(parsed.VariantGuid) ? parsed.BlueprintGuid : parsed.VariantGuid;
            // TryGetBlueprint<T> casts hard and throws on another type, so load untyped and use `as`.
            var bp = ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(guid);
            string name = (bp as BlueprintUnitFact)?.Name ?? (bp as BlueprintItem)?.Name;
            if (!string.IsNullOrEmpty(name)) return name;
            return abilityKey.Substring(0, System.Math.Min(8, abilityKey.Length)) + "\u2026";
        }

        // Buffs are unit facts; resources and nameless blueprints fall back to the internal name.
        static string DescribeBlueprint(string guid) {
            if (string.IsNullOrEmpty(guid)) return "?";
            var bp = ResourcesLibrary.TryGetBlueprint<BlueprintScriptableObject>(guid);
            string name = (bp as BlueprintUnitFact)?.Name;
            if (string.IsNullOrEmpty(name)) name = bp?.name;
            return string.IsNullOrEmpty(name) ? guid.Substring(0, System.Math.Min(8, guid.Length)) + "\u2026" : name;
        }

        static readonly RuleSummary.Names summaryNames = new RuleSummary.Names {
            Ability = DescribeAbility,
            Blueprint = DescribeBlueprint,
            Unit = id => Engine.AllyProvider.Resolve(id)?.CharacterName ?? "?",
            Class = Engine.ClassProvider.GetLabel,
        };

        const int SummaryConditions = 2;

        // One ink line under the header of collapsed and preset-linked cards.
        void RenderSummary(Transform parent, TacticsRule source, bool isLinked) {
            string muted = "<color=#" + ColorUtility.ToHtmlStringRGB(Theme.InkMuted) + ">";
            string text = RuleSummary.Describe(source, summaryNames, SummaryConditions, w => muted + w + "</color>");

            var row = Widgets.Row(parent, "Summary", Theme.CollapsedBodyHeight);
            row.GetComponent<HorizontalLayoutGroup>().padding =
                new RectOffset((int)Theme.BandPaddingX, (int)Theme.BandPaddingX, 2, 2);
            var (sumObj, _s) = UIHelpers.Create("SummaryText", row.transform);
            Widgets.InRow(sumObj, 200f, 1f);
            var label = Widgets.InkLabel(sumObj, text, 14f, TextAlignmentOptions.MidlineLeft, Theme.Ink);
            label.raycastTarget = true;   // tooltip and click target
            if (RuleSummary.ConditionCount(source) > SummaryConditions)
                TooltipTrigger.Attach(sumObj, () => source.Name,
                    () => RuleSummary.Describe(source, summaryNames, int.MaxValue).Replace('|', '/'));

            if (!isLinked) {
                var open = sumObj.AddComponent<Button>();
                open.targetGraphic = label;
                open.transition = Selectable.Transition.None;
                open.onClick.AddListener(() => SetCollapsed(false));
                return;
            }
            var unlink = Widgets.InlineLink(row.transform, "UnlinkBtn", "button.unlink_edit".i18n(), () => {
                Engine.PresetRegistry.BreakLink(rule);
                MarkExpanded(rule);
                PersistEdit();
                RebuildBody();
            });
            TooltipTrigger.Attach(unlink, "button.unlink_edit".i18n(), "help.button.unlink");
        }
    }
}
