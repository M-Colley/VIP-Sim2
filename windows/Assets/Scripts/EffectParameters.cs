using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

/// <summary>
/// Which of an effect's fields a user can change.
///
/// The settings panel shows these and a saved profile has to hold the same ones. The two kept
/// separate lists, and a profile lost eleven parameters that the panel offers.
/// </summary>
public static class EffectParameters
{
    // Internal state, or settings that only make sense to a developer.
    private static readonly HashSet<string> Hidden = new HashSet<string>
    {
        "LinkEyes", "Foveat_d", "Rise_d", "Rise_exp", "Amp_deg", "kernalSigma", "AutomaticTimer",
        "useBrightness", "useContrast", "inpainterTexture", "useFieldTexture", "useComputeShader",
        "baselineErr_deg", "direction_deg", "artificialRotation", "useNullingField",
        "LumContribution", "blurType", "gazeContingent",
    };

    public static bool IsAdjustable(FieldInfo f) =>
        (f.FieldType == typeof(float) || f.FieldType == typeof(bool) || f.FieldType.IsEnum) &&
        !Hidden.Contains(f.Name);

    /// <summary>What a profile stores: the adjustable fields without running clocks.</summary>
    public static IEnumerable<FieldInfo> Saved(Type effect) =>
        effect.GetFields(BindingFlags.Public | BindingFlags.Instance)
              .Where(f => IsAdjustable(f) && f.Name != "Timer");
}
