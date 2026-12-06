# Bundle size

What the client's initial bundle (the JavaScript and CSS the app downloads before the first page shows) is made of,
and why a file is in it. Rules and numbers: [bundle-size](../../docs/development/bundle-size.md).

```sh
# a production build with its stats file, outside wwwroot (from src/Sfe.Web)
npx ng build --stats-json --output-path <tmp>/sfe-bundle

# bytes per package / source folder and per file, biggest first
node agents/tools/bundle-size/breakdown.mjs <tmp>/sfe-bundle/browser-stats.json --top 40

# the chain of static imports from main.ts to a file ("not initial" when only import() or @defer reach it)
node agents/tools/bundle-size/why.mjs <tmp>/sfe-bundle/browser-stats.json files/properties/properties.dialog.ts @use-gesture/core

# what grew or shrank in the initial bundle between two builds (an older commit: build it in a worktree of its own)
node agents/tools/bundle-size/compare.mjs <tmp>/sfe-bundle-old/browser-stats.json <tmp>/sfe-bundle/browser-stats.json

# before taking a style partial out of styles.css (a bundle linked later): later rules naming its classes
node agents/tools/bundle-size/css-overlap.mjs reader --was-before tags
```

- The sizes are esbuild's `bytesInOutput`, before Angular's last minification: compare them with one another, don't
  add them up to the size `ng build` prints.
- A target is matched by the end of its path (`includes`): give enough of it to be unique.
- An older commit's build: `git worktree add --detach <tmp>/sfe-old <commit>`, a junction of its
  `src/Sfe.Web/node_modules` to this checkout's (`mklink /J`; same `package-lock.json`), then `npx ng build
  --stats-json` there. `compare.mjs` matches files across checkouts. Remove the worktree after.
- Never run the e2e tests or `dotnet build` of `Sfe.Api` in that worktree while the junction is there: its client
  build runs `npm ci`, which empties the `node_modules` the junction points to (the other checkout's; `npm ci` there
  again). Before `git worktree remove`, `rmdir` the junction (it removes the link only).
- The CSS isn't in these numbers: `ng build` prints the `styles-*.css` size; `npx esbuild --bundle --minify
  src/styles/<partial>.css | wc -c` gives one partial's.
