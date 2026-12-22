using SPTarkov.DI.Annotations;
using SPTarkov.Server.Web.Models.Configs;
using SPTarkov.Server.Web.Services;

namespace XPRates;

/// <summary>
///     Lists config.json in the SIC config editor (Configs -> Mod configs -> XP Rates).
///     "Apply" changes the running server, "Save" writes config.json and also applies.
/// </summary>
[Injectable]
public class XpRatesConfigProvider(XpRatesConfigStore store) : IConfigEditorConfigProvider
{
    public IEnumerable<ConfigEditorConfigRegistration> GetConfigs()
    {
        yield return ConfigEditorConfigRegistration.Create("xprates", "XP Rates", store.Config, store.ConfigPath) with
        {
            // SIC has already copied the edited values into store.Config
            OnAppliedToRuntimeAsync = (_, _) =>
            {
                store.NotifyChanged("applied in SIC");
                return ValueTask.CompletedTask;
            },
            SaveToDiskAsync = async (edited, cancellationToken) =>
            {
                await store.SaveAndApplyAsync((XpRatesConfig)edited, cancellationToken);
            },
        };
    }
}
