namespace StudentID.Core.Constants;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Registrar = "Registrar";
    public const string Verifier = "Verifier";

    public static readonly IReadOnlyList<string> All = [Admin, Registrar, Verifier];
}
