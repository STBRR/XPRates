using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace XPRates;

/// <summary>
///     Runs with the lowest priority (after other mods have added or changed quests, items and bots)
/// </summary>
[Injectable]
public class XpRatesLoader(XpRatesApplier applier) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        applier.Initialize();
        return Task.CompletedTask;
    }
}
