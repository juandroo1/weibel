namespace Weibel.Core;

/// <summary>A setting is missing or invalid; the message names the variable and is shown to the user.</summary>
public sealed class WeibelConfigurationException(string message) : Exception(message);
