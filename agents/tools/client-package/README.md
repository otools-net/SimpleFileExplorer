# Checking the client package

`check.sh` checks a packed `Otools.Net.Sfe.Client` (`.nupkg` and `.snupkg`) before it is published on nuget.org:
id, version, MIT licence, readme, project page, repository with its commit, both targets' DLL and XML docs, and the
symbols' SourceLink map to the commit on GitHub. CI runs it before every push to nuget.org (`docker-image.yml`, job `nuget`);
note: [client-library](../../docs/features/client-library.md#packaging).

```sh
dotnet pack src/Sfe.Client -c Release -o <tmp>/sfe-pack
bash agents/tools/client-package/check.sh <tmp>/sfe-pack 1.88.0 --no-sourcelink
```

- `--no-sourcelink` locally when the clone's `origin` is an SSH alias (`git@github-otools:…`): SourceLink knows only
  `github.com` addresses and leaves the map empty (`Source Link is empty` in a `-v:n` build). To check it anyway, as
  CI builds: clone into a temp folder, `git remote set-url origin https://github.com/otools-net/SimpleFileExplorer`,
  `GITHUB_ACTIONS=true dotnet pack …` there, then run the check without the option.
- Needs `unzip` (Git Bash, GitHub's Ubuntu runners).
