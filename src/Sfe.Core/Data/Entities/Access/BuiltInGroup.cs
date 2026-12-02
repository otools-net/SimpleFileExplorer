namespace Otools.Net.Sfe.Core.Data;

/// <summary>The groups each library is made with, which cannot be deleted (<see cref="UserGroup.BuiltIn"/>).</summary>
public enum BuiltInGroup
{
    /// <summary>Those who run the library.</summary>
    Administrators,

    /// <summary>Its users with an account.</summary>
    Users,

    /// <summary>Its rights are those of the visitors without an account, and of guest accounts by default.</summary>
    Guests,
}
