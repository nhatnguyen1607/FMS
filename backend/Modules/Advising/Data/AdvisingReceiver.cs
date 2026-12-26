using Fms.Shared.Interfaces;

namespace Fms.Advising.Data;

internal sealed class AdvisingReceiver(AdviserReceiver advisers, ResultReceiver results)
{
    internal async Task ReceiveAsync(SchoolDelivery delivery, CancellationToken ct)
    {
        var problems = new List<string>();
        await advisers.ReceiveAsync(delivery, problems, ct);
        await results.ReceiveAsync(delivery, problems, ct);
        SchoolDataException.ThrowIfAny(problems);
    }
}
