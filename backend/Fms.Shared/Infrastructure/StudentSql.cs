namespace Fms.Shared.Infrastructure;

/// <summary>Conditions on the shared list of students. Each module decides itself what they mean for its work.</summary>
public static class StudentSql
{
    /// <summary>False for whoever was expelled or has graduated.</summary>
    public const string Studying = "study_status='STUDYING'";
}
