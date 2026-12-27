namespace Fms.Files.Interfaces;

/// <summary>Looks for harmful content in a file before FMS keeps it.</summary>
internal interface IVirusScanner
{
    Task<ScanResult> ScanAsync(Stream content, CancellationToken ct);
}

/// <summary>Only a clean file may be kept.</summary>
internal enum ScanResult { Clean, Infected, TooLarge, Unavailable }
