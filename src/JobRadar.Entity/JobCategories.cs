namespace JobRadar.Entity;

public static class JobCategories
{
    /// <summary>Current list. Order matters: the labeling UI maps keys 1-9 to it.</summary>
    public static readonly string[] All =
        ["Backend/.NET", "Frontend", "Full-stack", "AI/ML", "Data", "Cloud/DevOps", "Game", "Embedded", "Genel Yazılım"];

    /// <summary>Frozen list used by prompt v1, so v1 stays reproducible and its stored results stay valid.</summary>
    public static readonly string[] V1 = ["Backend/.NET", "Frontend", "Full-stack", "AI/ML", "Game", "Embedded", "Other"];

    public static string[] For(string promptVersion) => promptVersion == "v1" ? V1 : All;
}
