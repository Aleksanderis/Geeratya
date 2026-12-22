using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>Store the token under the profile's credential key, then save the catalog.</summary>
public sealed record AddProfileEffect(Profile Profile, SecretText Token, ProfileCatalog Catalog) : Effect
{
    /// <summary>The form as it was saved, brought back with the reason when the save does not work out.</summary>
    public ProfileForm? Form { get; init; }

    /// <summary>The user chose the token file for the case that the secret store cannot take the token.</summary>
    public bool KeepInFile { get; init; }
}
