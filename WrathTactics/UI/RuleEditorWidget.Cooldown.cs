using TMPro;
using UnityEngine;
using WrathTactics.Engine;
using WrathTactics.Localization;

namespace WrathTactics.UI {
    public partial class RuleEditorWidget {
        void SetupCooldownRow(Transform parent) {
            if (CooldownPolicy.HasCooldown(rule.Action.Type)) SetupCooldownInput(parent);
            SetupFiringOptions(parent);
        }

        void SetupCooldownInput(Transform parent) {
            var row = Widgets.Row(parent, "CooldownRow", Theme.RowHeight);

            var (lbl, _) = UIHelpers.Create("CdLabel", row.transform);
            Widgets.InRow(lbl, 0f, 0.25f);
            Widgets.SectionLabel(lbl, "cooldown.label".i18n());

            var cdInput = UIHelpers.CreateTMPInputFieldInRow(row, "CdInput", 90f, 0f,
                rule.CooldownRounds.ToString(), 16f, TMP_InputField.ContentType.IntegerNumber);
            TooltipTrigger.Attach(cdInput.gameObject, "cooldown.label".i18n().TrimEnd(':', ' '), "help.field.cooldown");
            cdInput.onEndEdit.AddListener(v => {
                if (int.TryParse(v, out int rounds))
                    rule.CooldownRounds = Mathf.Max(0, rounds);
                PersistEdit();
            });

            // Trailing flexible spacer keeps the input at its preferred width.
            var (spacer, _s) = UIHelpers.Create("Spacer", row.transform);
            Widgets.InRow(spacer, 0f, 0.55f);
        }

        void SetupFiringOptions(Transform parent) {
            var once = Widgets.Checkbox(parent, "OncePerCombat", "cooldown.once_per_combat".i18n(), rule.OncePerCombat, v => {
                rule.OncePerCombat = v;
                PersistEdit();
            });
            TooltipTrigger.Attach(once, "cooldown.once_per_combat".i18n(), "help.field.once_per_combat");
            // No effect on action types that never issue a Standard command, so not offered there.
            if (!InterruptProtection.AppliesTo(rule.Action.Type)) return;
            var uninterruptible = Widgets.Checkbox(parent, "Uninterruptible", "cooldown.uninterruptible".i18n(), rule.Uninterruptible, v => {
                rule.Uninterruptible = v;
                PersistEdit();
            });
            TooltipTrigger.Attach(uninterruptible, "cooldown.uninterruptible".i18n(), "help.field.uninterruptible");
        }
    }
}
