using Npgsql;

namespace Fms.Research.Data;

internal sealed class ConferenceReader(NpgsqlDataSource database) : ProposalReader(database, ProposalSql.Conferences)
{
    protected override string Item => """
        'name',p.name,'heldOn',p.held_on,'place',p.place,'hasProceedings',p.proceedings_file_id IS NOT NULL
        """;
    protected override string Joins => "JOIN users creator ON creator.id=p.created_by";
    protected override string Details => $"""
        'createdBy',creator.full_name,'planFile',CASE WHEN @plans THEN {FileName("plan_file_id")} END,
        'proceedingsFile',{FileName("proceedings_file_id")}
        """;
    protected override string Filters => """
        (@start IS NULL OR p.held_on>=@start) AND (@end IS NULL OR p.held_on<=@end)
        AND (@search IS NULL OR p.name ILIKE @search OR p.place ILIKE @search)
        """;
    protected override string Match => $"({ProposalSql.Matches} OR (@state='WITH_PROCEEDINGS' AND p.proceedings_file_id IS NOT NULL))";
    protected override string Order => "p.held_on DESC";
    protected override string Counts => """
        'approved',count(*) FILTER (WHERE state='APPROVED'),'withProceedings',count(proceedings_file_id)
        """;
}
