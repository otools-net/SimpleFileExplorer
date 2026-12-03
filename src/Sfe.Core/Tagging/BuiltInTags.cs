namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>
/// Tags every library starts with, as in TagStudio: "Favorite" and "Archived" (hidden from search), both under the
/// "Meta Tags" category. They can be edited but not deleted.
/// </summary>
public static class BuiltInTags
{
    /// <summary>Id of "Archived", a hidden tag: archived files are left out of search results.</summary>
    public const int Archived = 1;

    /// <summary>Id of "Favorite".</summary>
    public const int Favorite = 2;

    /// <summary>Id of "Meta Tags", the category of the other two.</summary>
    public const int Meta = 3;

    /// <summary>The tag is one of these, which can't be deleted.</summary>
    public static bool IsBuiltIn(int tagId) => tagId is Archived or Favorite or Meta;

    // Seed data (HasData) uses anonymous objects: seeded entities cannot carry navigations.
    internal static object[] Tags =>
        [
            new
            {
                Id = Archived,
                Name = "Archived",
                Shorthand = (string?)null,
                Color = (string?)"red",
                IsCategory = false,
                IsHidden = true,
                DisambiguationId = (int?)null,
            },
            new
            {
                Id = Favorite,
                Name = "Favorite",
                Shorthand = (string?)null,
                Color = (string?)"yellow",
                IsCategory = false,
                IsHidden = false,
                DisambiguationId = (int?)null,
            },
            new
            {
                Id = Meta,
                Name = "Meta Tags",
                Shorthand = (string?)null,
                Color = (string?)null,
                IsCategory = true,
                IsHidden = false,
                DisambiguationId = (int?)null,
            },
        ];

    internal static object[] Aliases =>
        [
            new
            {
                Id = 1,
                TagId = Archived,
                Name = "Archive",
            },
            new
            {
                Id = 2,
                TagId = Favorite,
                Name = "Favorited",
            },
            new
            {
                Id = 3,
                TagId = Favorite,
                Name = "Favorites",
            },
            new
            {
                Id = 4,
                TagId = Meta,
                Name = "Meta",
            },
            new
            {
                Id = 5,
                TagId = Meta,
                Name = "Meta Tag",
            },
        ];

    internal static object[] Parents =>
        [new { ParentId = Meta, ChildId = Archived }, new { ParentId = Meta, ChildId = Favorite }];
}
