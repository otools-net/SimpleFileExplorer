# Reset attacks: password resets by e-mail attacked on a local server

`attack.mjs` builds `Sfe.Api` (without the client), starts it on a fresh SQLite database with mail written as files
(`Sfe:Mail:Transport` `Folder`) and `Sfe:PublicAddress` `https://files.example.com/`, sets it up with a few
accounts, then attacks the reset routes (`session/password-reset`, `…/complete`). One line per check, PASS or FAIL;
the exit code is 1 when one failed. Feature notes: [mail](../../docs/features/mail.md),
[accounts](../../docs/features/accounts.md); vectors: [security](../../docs/development/security.md).

```sh
node agents/tools/reset-attacks/attack.mjs                 # build, start, attack, stop (~2 minutes)
node agents/tools/reset-attacks/attack.mjs --skip-build    # reuse the last build of the work folder
node agents/tools/reset-attacks/attack.mjs --keep          # leave SFE running afterwards (stop it by hand)
#   --work <folder> (default <tmp>/sfe-reset-attacks), --port <n> (default 5191)
```

What it tries (accounts made by the administrator, each with a confirmed `<name>@example.com`):

- **Enumeration**: asks for a code for an account with an address, one without (`bob`), a disabled one (`dee`), an
  unknown name and the administrator (no address). The answers must be identical, and as fast (medians of 25 asks
  each within 10 ms: the work runs after the answer). A wrong code must answer the same for a real and an unknown
  name. Only `ann` gets a message, once.
- **Host header**: asks with `Host`, `X-Forwarded-Host` and `X-Forwarded-Proto` of an attacker. The link in the
  message must be at the configured public address, never the request's, with the code in the fragment
  (`reset#u=…&c=…`), not in a query a proxy would log.
- **Code guessing**: wrong codes count as wrong sign-ins (`Sfe:Security:MaxFailedSignIns`): cut off after a few, and
  then the right code waits too. The code has 16 characters of 32 (80 bits).
- **Code reuse**: a code works once and signs nobody in (no session cookie); a password changed meanwhile by an
  administrator voids it (the code follows the security stamp).
- **Mail bombing**: 40 asks at once for one account, its name in other cases and with spaces, mail one message (one
  a minute, 5 an hour per account); 500 unknown names at once all answer, and an account asking after them still
  gets its code within 10 seconds (the asks are worked one at a time).

Left out, on purpose:

- The limit per address (`Sfe:Security:SignInsPerMinute`, 429): set very high here so that the limits per account
  show; [security-check](../security-check/README.md) attacks it through a proxy.
- Asks from many addresses (only `127.0.0.1` here): the limits per account don't depend on the address.
- Waiting out the hour's 5 messages or a code's 30 minutes: the unit tests do it with a fake clock
  (`PasswordResetLimitsTests`, `ResetCodesTests`).

Results: the security note's "Attack vectors to test" (password resets by e-mail).
