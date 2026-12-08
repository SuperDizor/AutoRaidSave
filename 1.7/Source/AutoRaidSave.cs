using HarmonyLib;
using RimWorld;
using Verse;
using System;
using System.Linq;
using System.Reflection;

namespace AutoRaidSave
{
    [StaticConstructorOnStartup]
    public static class AutoRaidSave_Init
    {
        static AutoRaidSave_Init()
        {
            AutoRaidSaveLog.Debug("Mod loaded — initialization.");

            var harmony = new Harmony("com.montmod.autoraidsave");

            // Dynamically find the correct ReceiveLetter overload
            MethodInfo target = typeof(LetterStack)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(m =>
                {
                    if (m.Name != "ReceiveLetter") return false;
                    var parameters = m.GetParameters();
                    return parameters.Length >= 1 && parameters[0].ParameterType == typeof(Letter);
                });

            if (target == null)
            {
                AutoRaidSaveLog.Error("CRITICAL ERROR: No ReceiveLetter overload found.");
                return;
            }

            AutoRaidSaveLog.Debug($"Targeting ReceiveLetter method: {target}");

            harmony.Patch(
                target,
                postfix: new HarmonyMethod(
                    typeof(Patch_LetterStack_ReceiveLetter),
                    nameof(Patch_LetterStack_ReceiveLetter.Postfix)
                )
            );

            AutoRaidSaveLog.Debug("ReceiveLetter patch applied successfully.");
        }
    }

    public static class Patch_LetterStack_ReceiveLetter
    {
        // Harmony automatically injects matching parameters
        public static void Postfix(Letter let)
        {
            if (let?.def == null)
                return;

            bool isMajorThreat = let.def == LetterDefOf.ThreatBig;
            bool isMinorThreat = let.def == LetterDefOf.ThreatSmall;

            if ((isMajorThreat && !AutoRaidSaveMod.Settings.saveOnMajorThreats) ||
                (isMinorThreat && !AutoRaidSaveMod.Settings.saveOnMinorThreats))
            {
                AutoRaidSaveLog.Debug("Threat type ignored by settings.");
                return;
            }

            // If it's not a threat we care about at all
            if (!isMajorThreat && !isMinorThreat)
                return;

            AutoRaidSaveLog.Debug($"Threat letter detected: {let.def.defName}");

            try
            {
                if (!AutoRaidSaveMod.Settings.enabled)
                    return;

                // Cooldown check
                if (!AutoRaidSaveUtility.TryBeginSave())
                {
                    AutoRaidSaveLog.Debug("Cooldown active or save already pending, save skipped.");
                    return;
                }

                string saveName = AutoRaidSaveMod.Settings.overwriteSave
                    ? "AutoSaveRaid"
                    : $"AutoSaveRaid_{let.def.defName}_{DateTime.Now:yyyyMMdd_HHmmss}";

                // Delay save until raid generation is fully completed
                LongEventHandler.ExecuteWhenFinished(() =>
                {
                    try
                    {
                        if (AutoRaidSaveUtility.InCooldown())
                        {
                            AutoRaidSaveUtility.CancelPendingSave();
                            AutoRaidSaveLog.Debug("Cooldown became active before delayed save; save skipped.");
                            return;
                        }

                        GameDataSaveLoader.SaveGame(saveName);
                        AutoRaidSaveUtility.MarkSaved();

                        AutoRaidSaveLog.Debug("Save completed after raid generation.");
                    }
                    catch (Exception ex)
                    {
                        AutoRaidSaveUtility.CancelPendingSave();
                        AutoRaidSaveLog.Error("Delayed save error: " + ex);
                    }
                });
            }
            catch (Exception ex)
            {
                AutoRaidSaveUtility.CancelPendingSave();
                AutoRaidSaveLog.Error("Save error: " + ex);
            }
        }
    }
}
