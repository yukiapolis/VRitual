using UnityEngine;

// Keeps only the current run's role; scene objects retain their own references.
public static class RitualSession
{
    public static bool HasSelection { get; private set; }
    public static Gender SelectedGender { get; private set; }
    public static string MealMicrophone { get; internal set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForNewRun()
    {
        HasSelection = false;
        MealMicrophone = null;
        SelectedGender = Gender.Male;
    }

    internal static void ClearRoleSelection() => HasSelection = false;

    public static void SelectRole(Gender gender)
    {
        SelectedGender = gender;
        HasSelection = true;
    }
}
