using Fms.Catalog.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Fms.Catalog.Data;

/// <summary>Reads the semesters from the configuration until the API of the school is connected.</summary>
internal sealed class ConfiguredSemesters(IConfiguration configuration) : ISemesterSource
{
    public Task<IReadOnlyList<SchoolSemester>> ReadAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<SchoolSemester>>(configuration.GetSection("Semesters").Get<SchoolSemester[]>() ?? []);
}
