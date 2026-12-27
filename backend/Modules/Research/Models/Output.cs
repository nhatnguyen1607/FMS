namespace Fms.Research.Models;

/// <summary>The table has three statuses (document 02, section 2.3). An approval is a time on a verified row.</summary>
internal static class OutputStatus
{
    internal const string Pending = "PENDING";
    internal const string Verified = "VERIFIED";
    internal const string Approved = "APPROVED";
    internal const string Rejected = "REJECTED";
    internal static readonly string[] All = [Pending, Verified, Approved, Rejected];
}

internal static class Category
{
    internal static readonly string[] All = ["ISI_Q12", "ISI_Q34", "SCOPUS", "DOMESTIC", "PROJECT", "BOOK"];
}

internal static class AuthorRole
{
    internal const string Lead = "FIRST_CORR";
    internal const string CoAuthor = "CO_AUTHOR";
    internal static readonly string[] All = [Lead, CoAuthor];
}

internal sealed record Person(Guid Id, string Name);

/// <summary>What a lecturer declares about an output, without the evidence.</summary>
internal sealed record OutputContent(short AcademicYear, string Category, string Title, string? DoiOrCode, string? IssnIsbn, int TotalAuthors);

/// <summary>OwnHours is filled in on the list of a person's own outputs, and null when a number is missing.</summary>
internal sealed record OutputSummary(Guid Id, string Status, OutputContent Content, Person DeclaredBy, Guid? FacultyId, string? FacultyName,
    string[] Authors, string? OwnRole, DateTimeOffset DeclaredAt, DateTimeOffset? WaitingSince, decimal? OwnHours = null, bool MayDecide = false);

internal sealed record OutputCounts(int Pending, int Verified, int Approved, int Rejected);

internal sealed record OutputPage(IReadOnlyList<OutputSummary> Items, int Total, int Page, int PageSize, OutputCounts Counts);

internal sealed record Author(Guid Id, string Name, string? DepartmentName, string Role, decimal? Hours);

internal sealed record Review(string? VerifiedBy, DateTimeOffset? VerifiedAt, string? ApprovedBy, DateTimeOffset? ApprovedAt, string? Note);

/// <summary>Missing holds the codes of the numbers that the faculty has not approved.</summary>
internal sealed record OutputHours(decimal? Total, decimal? LeadShare, IReadOnlyList<string> Missing);

internal sealed record OutputDetail(OutputSummary Output, DateTimeOffset Version, string FileName, Review Review, IReadOnlyList<Author> Authors,
    OutputHours Hours, OutputActions Can, IReadOnlyList<AuthorRequest> Requests);

internal sealed record AuthorRequest(Guid Id, string Name, string? DepartmentName, string Role, DateTimeOffset RequestedAt);

internal sealed record OwnRequest(Guid Id, string Title, string DeclaredBy, string Role, DateTimeOffset RequestedAt);

/// <summary>What a co-author needs to recognise an output that somebody else declared.</summary>
internal sealed record OutputMatch(Guid Id, string Status, OutputContent Content, string DeclaredBy, bool IsOwn, bool HasLead, int LinkedAuthors, bool IsWaiting);
