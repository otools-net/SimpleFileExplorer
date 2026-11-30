# Changelog

What each version of SFE added or fixed. What an upgrade changes for an existing install (database, settings, first
scan) is in [docs/upgrading.md](docs/upgrading.md).

## Unreleased

### Added

- **The C# client library on nuget.org**, as `Otools.Net.Sfe.Client` (`dotnet add package
  Otools.Net.Sfe.Client`), with each release, its symbols with SourceLink to the source on GitHub. Its files in a
  release are named after it too (`Otools.Net.Sfe.Client.<version>.nupkg`, was `Sfe.Client.<version>.nupkg`); the
  namespace is unchanged. See [docs/reference/client-library.md](docs/reference/client-library.md#installing-it).

### Changed

- **Breaking: file fingerprints, version 2.** A file's fingerprint (duplicates, moved files) is now made from its
  first and last megabyte and its size (XxHash128), no longer from its first megabyte alone (SHA-1): files that
  differ only at their end are no longer taken for duplicates. Fingerprints read `2:` and 32 hexadecimal digits
  (in `api/v1/duplicates` and Sfe.Client's `DuplicateGroup.Fingerprint`). The update clears the old ones
  (SQL Server migration; SQLite at start) and the next scan makes them again, reading up to 2 MB of each file;
  meanwhile duplicates leave those files out and missing files recorded before are recognised by name, size and
  date. See [docs/upgrading.md](docs/upgrading.md#to-20).

### Fixed

- On phones, **Administration** at the top of an administration page (back to the list of sections) was too small a
  target for a finger: it is now 24 px high.

## Earlier versions

- 1.x (1.33.0 to 1.87.0): [changelog/1.x.md](changelog/1.x.md)
