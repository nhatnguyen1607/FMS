using Fms.Files.Data;
using Fms.Files.Interfaces;
using Fms.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Files;

public static class FilesModule
{
    public static void AddFiles(this IServiceCollection services)
    {
        services.AddSingleton<IVirusScanner, ClamAvScanner>();
        services.AddSingleton<IFileStore, FileStore>();
        services.AddSingleton<IRecordNames, FilesRecordNames>();
    }
}
