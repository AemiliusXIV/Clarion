using ECommons.Automation;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Clarion.Interop;
using Clarion.Model;

namespace Clarion.Services;

/// <summary>
/// Writes a preset directly into AgentLookingForGroup's StoredRecruitmentInfo, then submits it.
/// Submitting is Callback.Fire(addon, true, 0) on LookingForGroupCondition, the same call the
/// auto-refresh uses to re-confirm an edited listing.
///
/// The LookingForGroupCondition form has to be open already. PresetLauncher takes care of opening
/// it when it isn't.
/// </summary>
public static class RecruitmentApplier
{
    public enum ApplyResult
    {
        Success,
        ConditionAddonNotOpen,
        AgentUnavailable,
        // The form's own field-update function wasn't found (usually a signature broken by a patch).
        DutySelectUnavailable,
        // The preset's duty isn't in the selected category's list. Nothing was written or posted.
        DutyNotFound,
    }

    public static unsafe ApplyResult Apply(PartyFinderPreset preset, bool submit)
    {
        var agent = AgentLookingForGroup.Instance();
        if (agent == null)
        {
            DevLog.Info("[PFP apply] agent unavailable");
            return ApplyResult.AgentUnavailable;
        }

        var conditionAddon = Plugin.GameGui.GetAddonByName<AtkUnitBase>("LookingForGroupCondition");
        if (conditionAddon == null || !conditionAddon->IsVisible)
        {
            DevLog.Info("[PFP apply] LookingForGroupCondition addon not open/visible");
            return ApplyResult.ConditionAddonNotOpen;
        }

        // Duty first, via the form's own operations (category op 12 -> duty scan op 13). These
        // update live and reset the role slots, so they MUST run before the struct writes below,
        // or op 13's reset would wipe the roles we set.
        //
        // If the duty can't be selected we stop here. Writing the rest and submitting would post the
        // listing under whatever duty the form happened to hold.
        if (preset.Category != AgentLookingForGroup.DutyCategory.None)
        {
            var ops = Plugin.Instance.RecruitmentOps;
            if (!ops.Available || !ops.SelectCategory((uint)preset.Category))
            {
                Plugin.Log.Warning("Apply stopped: duty selection is unavailable (update-values signature not found).");
                return ApplyResult.DutySelectUnavailable;
            }

            // DutyId 0 means the category has no specific duty (e.g. a hunt train = "The Hunt / Refer
            // to Comment"); selecting the category is enough, and scanning for duty 0 would only
            // disturb the selection.
            if (preset.DutyId != 0 && !ops.SelectDutyById(preset.DutyId))
            {
                Plugin.Log.Warning($"Apply stopped: duty {preset.DutyId} not found in category {preset.Category}.");
                return ApplyResult.DutyNotFound;
            }
        }

        WriteToAgent(agent, preset);

        if (submit)
        {
            DevLog.Info("[PFP apply] firing submit callback (0) on LookingForGroupCondition");
            Callback.Fire(conditionAddon, true, 0);
        }
        else
        {
            // Fill-only: reopen the form so the struct-written fields (roles, comment, objective,
            // loot, language, one-per-job) display. Duty/category are already live via ops.
            DevLog.Info("[PFP apply] fields written (fill-only); reopening form to refresh display");
            Plugin.Instance.RecruitmentOps.ReopenCriteriaForm();
        }

        return ApplyResult.Success;
    }

    private static unsafe void WriteToAgent(AgentLookingForGroup* agent, PartyFinderPreset preset)
    {
        ref var info = ref agent->StoredRecruitmentInfo;

        DevLog.Info($"[PFP apply] writing preset \"{preset.Name}\": Category={preset.Category} Duty={preset.DutyId} " +
            $"Objective={preset.Objective} Loot={preset.LootRule} OnePerJob={preset.OnePlayerPerJob} Lang={preset.LanguageFlags} " +
            $"Slots={preset.NumberOfSlotsInMainParty} Groups={preset.NumberOfGroups} Comment=\"{preset.Comment}\"");

        info.SelectedCategory = preset.Category;
        info.SelectedDutyId = preset.DutyId;
        info.Objective = preset.Objective;
        info.BeginnerFriendly = (byte)(preset.BeginnerFriendly ? 1 : 0);
        info.CompletionStatus = preset.CompletionStatus;
        info.DutyFinderSettingFlags = preset.DutyFinderSettingFlags;
        info.LootRule = preset.LootRule;
        info.LanguageFlags = preset.LanguageFlags;
        info.NumberOfSlotsInMainParty = preset.NumberOfSlotsInMainParty;
        info.LimitRecruitingToWorld = (byte)(preset.LimitRecruitingToWorld ? 1 : 0);
        info.OnePlayerPerJob = (byte)(preset.OnePlayerPerJob ? 1 : 0);
        info.NumberOfGroups = preset.NumberOfGroups;

        var slotFlags = info.SlotFlags;
        for (var i = 0; i < slotFlags.Length && i < preset.SlotFlags.Count; i++)
            slotFlags[i] = preset.SlotFlags[i];

        FixedSpanText.Write(info.Comment, preset.Comment);
    }
}
