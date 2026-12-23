using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WrathTactics.Engine;
using WrathTactics.Localization;
using WrathTactics.Logging;
using WrathTactics.Models;
using WrathTactics.Persistence;

namespace WrathTactics.UI {
    public partial class RuleEditorWidget : MonoBehaviour {
        TacticsRule rule;
        public TacticsRule Rule => rule;
        int index;
        List<TacticsRule> ruleList;
        Action onChanged;
        string unitId;
        bool editsPreset;   // PresetPanel's inline editor: PersistEdit saves the preset file
        // Rules shown with their full editor. Session state only: every card starts collapsed when
        // the panel opens (TacticsPanel clears the set), new and copied rules start expanded.
        static readonly HashSet<TacticsRule> expandedRules = new HashSet<TacticsRule>();
        public static void MarkExpanded(TacticsRule r) => expandedRules.Add(r);
        public static void CollapseAllRules() => expandedRules.Clear();

        bool IsLinked => !string.IsNullOrEmpty(rule.PresetId) && Engine.PresetRegistry.Get(rule.PresetId) != null;
        // The preset editor has no header to click, so it is always open.
        bool IsCollapsed => !hideHeader && !expandedRules.Contains(rule);

        public void SetCollapsed(bool collapsed) {
            if (hideHeader || IsLinked || collapsed == IsCollapsed) return;
            if (collapsed) expandedRules.Remove(rule);
            else expandedRules.Add(rule);
            RebuildBody();
        }

        bool hideHeader;  // when true, skip the list-entry header (used by the preset editor)
        // Set by SetupReservoirRow on every rebuild: whether that optional row was built, so
        // UpdateHeight counts it (a missed row made the card too short and clipped Cooldown).
        bool reservoirRowShown;

        GameObject enabledDot;
        LayoutElement layoutElement;
        float bodySpacing;

        // The body container that holds conditions + action + target rows
        GameObject bodyContainer;
        ScrollRect bodyScrollRect;

        // Spell/ability picker — search-overlay button. Rebuilt on ActionType change;
        // icon/label refreshed when the user picks a new entry or when the entries list
        // is re-resolved (e.g. after loading a save).
        GameObject spellPickerButton;
        Image spellPickerIcon;
        TextMeshProUGUI spellPickerLabel;
        List<SpellDropdownProvider.SpellEntry> currentSpellEntries;

        public void Init(TacticsRule rule, int index, List<TacticsRule> ruleList, Action onChanged, string unitId = null, bool hideHeader = false, bool editsPreset = false) {
            this.rule = rule;
            this.index = index;
            this.ruleList = ruleList;
            this.onChanged = onChanged;
            this.unitId = unitId;
            this.hideHeader = hideHeader;
            this.editsPreset = editsPreset;
            BuildUI();
        }

        void BuildUI() {
            var root = gameObject;
            // Card = ink frame on the page sheet (spec §3.1). The sheet supplies the paper.
            Widgets.ApplyCard(root);
            layoutElement = root.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = Theme.MinCardHeight;

            // ScrollRect wrapper — clips body content when card exceeds max height
            var (scrollObj, scrollObjRect) = UIHelpers.Create("BodyScroll", root.transform);
            scrollObjRect.FillParent();
            scrollObjRect.offsetMin = new Vector2(Theme.CardPadding, Theme.CardPadding);
            scrollObjRect.offsetMax = new Vector2(-Theme.CardPadding, -Theme.CardPadding);

            var (viewport, viewportRect) = UIHelpers.Create("Viewport", scrollObj.transform);
            viewportRect.FillParent();
            viewport.AddComponent<RectMask2D>();

            // Body container — content inside the scroll viewport
            var (body, bodyRt) = UIHelpers.Create("Body", viewport.transform);
            bodyContainer = body;
            bodyRt.SetAnchor(0, 1, 1, 1);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.sizeDelta = new Vector2(0, 0);

            var vlg = body.AddComponent<VerticalLayoutGroup>();
            bodySpacing = Theme.RowGap * 0.66f;   // ≈4 at scale 1; UpdateHeight reads it
            vlg.spacing = bodySpacing;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.padding = new RectOffset(0, 0, 2, 2);

            var csf = body.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            bodyScrollRect = scrollObj.AddComponent<ClickSafeScrollRect>();
            bodyScrollRect.viewport = viewportRect;
            bodyScrollRect.content = bodyRt;
            bodyScrollRect.horizontal = false;
            bodyScrollRect.vertical = true;
            bodyScrollRect.scrollSensitivity = 30f;
            bodyScrollRect.enabled = false; // only enabled when content overflows max height

            RebuildBody();
        }

        void RebuildBody() {
            if (bodyContainer == null) return;

            // Clear existing body children
            for (int i = bodyContainer.transform.childCount - 1; i >= 0; i--)
                Destroy(bodyContainer.transform.GetChild(i).gameObject);

            // Resolve once per rebuild — used by header tint, body branch, and UpdateHeight.
            var linkedPreset = !string.IsNullOrEmpty(rule.PresetId) ? Engine.PresetRegistry.Get(rule.PresetId) : null;

            // Header row — inside VLG as first child (skipped when embedded in the preset editor)
            if (!hideHeader)
                CreateHeader(bodyContainer.transform, linkedPreset);

            if (linkedPreset != null) {
                RenderSummary(bodyContainer.transform, linkedPreset, isLinked: true);
                UpdateHeight(summaryOnly: true);
                return;
            }
            if (IsCollapsed) {
                RenderSummary(bodyContainer.transform, rule, isLinked: false);
                UpdateHeight(summaryOnly: true);
                return;
            }

            // IF: label row
            Widgets.SectionLabelRow(bodyContainer.transform, "IfLabel", "section.if".i18n());

            // Condition groups
            for (int gi = 0; gi < rule.ConditionGroups.Count; gi++) {
                var group = rule.ConditionGroups[gi];
                var capturedGi = gi;

                // OR divider (between groups) — reuses the separator string minus its dashes
                if (gi > 0)
                    Widgets.OrDivider(bodyContainer.transform, "section.or_separator".i18n().Trim('-', ' '));

                // Condition rows in this group
                for (int ci = 0; ci < group.Conditions.Count; ci++) {
                    var condition = group.Conditions[ci];
                    var capturedCi = ci;

                    var (rowObj, _) = UIHelpers.Create($"CondRow_G{gi}_C{ci}", bodyContainer.transform);
                    var widget = rowObj.AddComponent<ConditionRowWidget>();
                    // Save only, no list rebuild. A text field reports onEndEdit on focus loss, i.e. on
                    // the mouse-down of the next click; rebuilding the cards there destroyed the control
                    // under the cursor before mouse-up and swallowed that click (Nexus report 2026-12-22).
                    // The row rebuilds itself where its layout depends on the edit.
                    widget.Init(condition,
                        () => PersistEdit(),
                        () => {
                            group.Conditions.RemoveAt(capturedCi);
                            if (group.Conditions.Count == 0)
                                rule.ConditionGroups.RemoveAt(capturedGi);
                            PersistEdit();
                            RebuildBody();
                        });
                }

                // "+ Condition" for this group; the last group also carries "+ OR" on the same row.
                var addRow = Widgets.Row(bodyContainer.transform, $"AddCond_G{gi}", Theme.InlineRowHeight);
                addRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset((int)Theme.BandPaddingX, 0, 0, 0);
                Widgets.InlineLink(addRow.transform, "AddCondition", "button.add_condition".i18n().TrimStart('+', ' '), () => {
                    group.Conditions.Add(new Condition());
                    PersistEdit();
                    RebuildBody();
                }, Icon.Add);
                if (gi == rule.ConditionGroups.Count - 1) {
                    string addOr = "button.add_or_group".i18n().TrimStart('+', ' ');
                    var orLink = Widgets.InlineLink(addRow.transform, "AddOr", addOr, () => {
                        rule.ConditionGroups.Add(new ConditionGroup { Conditions = { new Condition() } });
                        PersistEdit();
                        RebuildBody();
                    }, Icon.Add);
                    TooltipTrigger.Attach(orLink, addOr, "help.field.or_group");
                }
            }

            // If no groups exist, show a link to add the first condition (creates the first group)
            if (rule.ConditionGroups.Count == 0) {
                var addRow = Widgets.Row(bodyContainer.transform, "AddFirstCond", Theme.InlineRowHeight);
                addRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset((int)Theme.BandPaddingX, 0, 0, 0);
                Widgets.InlineLink(addRow.transform, "AddCondition", "button.add_condition".i18n().TrimStart('+', ' '), () => {
                    rule.ConditionGroups.Add(new ConditionGroup { Conditions = { new Condition() } });
                    PersistEdit();
                    RebuildBody();
                }, Icon.Add);
            }

            // Separator between the IF block and the action block
            Widgets.FlourishDivider(bodyContainer.transform);

            // THEN: action row
            SetupActionRow(bodyContainer.transform);

            // Arcane Reservoir row (CastSpell, arcanists only)
            SetupReservoirRow(bodyContainer.transform);

            // Fallback chain rows (CastSpell / CastAbility)
            SetupFallbackRows(bodyContainer.transform);

            // TARGET: target row
            SetupTargetRow(bodyContainer.transform);

            // Cooldown row
            SetupCooldownRow(bodyContainer.transform);

            // Update card height based on content
            UpdateHeight(summaryOnly: false);
        }

        void UpdateHeight(bool summaryOnly) {
            if (layoutElement == null) return;
            float headerH = hideHeader ? 0f : Theme.HeaderHeight;
            float pad = Theme.CardPadding * 2f + 4f;   // BodyScroll insets + VLG padding
            if (summaryOnly) {
                float gaps = (hideHeader ? 0 : 1) * bodySpacing;
                layoutElement.preferredHeight = headerH + Theme.CollapsedBodyHeight + gaps + pad;
                if (bodyScrollRect != null) {
                    bodyScrollRect.enabled = false;
                    // A body scrolled down while expanded would keep its offset and hide the summary.
                    bodyScrollRect.content.anchoredPosition = Vector2.zero;
                }
                return;
            }
            int condCount = rule.ConditionGroups.Sum(g => g.Conditions.Count);
            int groupCount = rule.ConditionGroups.Count;
            bool chainCapable = rule.Action.Type == ActionType.CastSpell
                             || rule.Action.Type == ActionType.CastAbility;
            int fallbackCount = chainCapable ? (rule.Action.FallbackAbilityIds?.Count ?? 0) : 0;
            int reservoirRows = reservoirRowShown ? 1 : 0;
            int protectRows = InterruptProtection.AppliesTo(rule.Action.Type) ? 1 : 0;

            int cooldownRows = CooldownPolicy.HasCooldown(rule.Action.Type) ? 1 : 0;

            // Rows rendered by RebuildBody, in order (keep in sync with it):
            // header | IF label | cond rows | per-group add row (or AddFirstCond) | (groups-1) OR dividers
            // | flourish | action row | [reservoir row] | fallback rows | [+Fallback row] | target row | [cooldown row]
            // | once-per-combat checkbox row | [uninterruptible checkbox row]
            int rows = (hideHeader ? 0 : 1) + 1 + condCount + Mathf.Max(groupCount, 1) + Mathf.Max(0, groupCount - 1)
                + 1 + 1 + reservoirRows + fallbackCount + (chainCapable ? 1 : 0) + 1 + cooldownRows
                + 1                                   // once-per-combat checkbox
                + protectRows                         // uninterruptible checkbox
                ;
            float height = headerH
                + Theme.SectionLabelHeight
                + condCount * Theme.RowHeight
                + Mathf.Max(groupCount, 1) * Theme.InlineRowHeight
                + Mathf.Max(0, groupCount - 1) * Theme.DividerHeight
                + Theme.DividerHeight                       // flourish
                + Theme.RowHeight                           // action
                + reservoirRows * Theme.RowHeight           // Arcane Reservoir
                + fallbackCount * Theme.RowHeight
                + (chainCapable ? Theme.InlineRowHeight : 0f)
                + Theme.RowHeight                           // target
                + cooldownRows * Theme.RowHeight            // cooldown
                + Theme.InlineRowHeight                     // once-per-combat checkbox
                + protectRows * Theme.InlineRowHeight       // uninterruptible checkbox
                + Mathf.Max(0, rows - 1) * bodySpacing
                + pad;
            layoutElement.preferredHeight = Mathf.Clamp(height, Theme.MinCardHeight, Theme.MaxCardHeight);
            if (bodyScrollRect != null)
                bodyScrollRect.enabled = height > Theme.MaxCardHeight;
        }

        void MoveRule(int direction) {
            int newIndex = index + direction;
            if (newIndex < 0 || newIndex >= ruleList.Count) return;
            ruleList.RemoveAt(index);
            ruleList.Insert(newIndex, rule);
            PersistEdit();
            onChanged?.Invoke();
        }

        void DeleteRule() {
            ruleList.Remove(rule);
            PersistEdit();
            onChanged?.Invoke();
        }

        void CloneRule() {
            // Resolve first so the clone holds materialized logic (not just a linked pointer).
            var source = Engine.PresetRegistry.Resolve(rule);
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(source);
            var copy = Newtonsoft.Json.JsonConvert.DeserializeObject<TacticsRule>(json);
            copy.Id = System.Guid.NewGuid().ToString();
            copy.Name = source.Name + "clone.suffix".i18n();
            copy.PresetId = null;  // standalone copy; never inherit the link
            copy.PackId = null;    // standalone copy; never inherit pack ownership either
            ruleList.Insert(index + 1, copy);
            MarkExpanded(copy);
            PersistEdit();
            onChanged?.Invoke();
        }

        void PromoteToPreset() {
            var preset = Engine.PresetRegistry.PromoteRuleToPreset(rule);
            if (preset == null) return;
            PersistEdit();
            onChanged?.Invoke();
        }

        /// <summary>
        /// Persists a field edit based on the widget's mode. In preset mode (PresetPanel) the
        /// widget edits a preset directly, so the preset file must be saved via PresetRegistry;
        /// ConfigManager.Save would write the per-save config, which doesn't contain the preset
        /// body. Every other widget edits a rule of the config — character AND Global tab.
        /// The mode is explicit: keying it on unitId == null also caught the Global tab, whose
        /// edits then landed in Presets/ as stray preset files and never in the config, and
        /// whose onChanged (RefreshRuleList) turned any build-time PersistEdit into an endless
        /// rebuild loop that hung the game (1.35.1).
        ///
        /// In preset mode we also fire onChanged so the parent PresetPanel can re-save and
        /// surface any write error in its status line. In config mode we skip onChanged
        /// to avoid rebuilding the rule list on every dropdown click.
        /// </summary>
        void PersistEdit() {
            if (editsPreset) {
                Engine.PresetRegistry.Save(rule);
                onChanged?.Invoke();
            } else {
                ConfigManager.Save();
            }
        }

        void ExportRuleToClipboard() {
            var source = Engine.PresetRegistry.Resolve(rule);
            var array = new System.Collections.Generic.List<TacticsRule> { source };
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(array, Newtonsoft.Json.Formatting.Indented);
            UnityEngine.GUIUtility.systemCopyBuffer = json;
            Logging.Log.UI.Info($"Copied rule '{source.Name}' to clipboard");
        }
    }
}
