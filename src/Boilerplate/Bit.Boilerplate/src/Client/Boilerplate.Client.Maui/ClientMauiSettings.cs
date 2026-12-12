//+:cnd:noEmit
using Boilerplate.Client.Core;
using Microsoft.Extensions.Options;

namespace Boilerplate.Client.Maui;

public partial class ClientMauiSettings : ClientCoreSettings
{

}

[OptionsValidator]
public partial class ClientMauiSettingsValidator : IValidateOptions<ClientMauiSettings>
{
}
