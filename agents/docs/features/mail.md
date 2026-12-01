# Mail sending

Code: `src/Sfe.Core/Mail/` (`MailSending`, `MailQueue`, `SmtpMailSender`, `SmtpFailures`, `FolderMailSender`,
`MailMessages`, `MailAddresses`, `MailPassword`), `Options/MailOptions.cs`, `Settings/MailSettings.cs`,
`src/Sfe.Api/MailWorker.cs`, `Security/MailPasswordProtection.cs`, `Endpoints/MailEndpoints.cs`; client
`settings/tabs/mail-settings.ts` and `admin/mail/mail-setup.component.ts` (Administration › System › E-mail). Tests:
`MailSendingTests`, `MailQueueTests`, `SmtpMailSenderTests` (with `Infrastructure/FakeSmtpServer`),
`MailSettingsTests`, `MailRouteTests`, `MailLiveTests` (Mailpit: [mail-check](../../tools/mail-check/README.md)). Plan: [account-recovery-plan](../development/account-recovery-plan.md).

## How it works

- **Library: MailKit 5** (MimeKit.Core, no BouncyCastle). 5.0 changed `SmtpClient.SendAsync`: it takes
  `new MailKit.SendRequest(message)` (and `MailTransport` clashes with MailKit's: qualify).
- **`Sfe:Mail` / `mail.*`**: `Transport` (`None` default, `Smtp`, `Folder`), `Host`, `Port` (587), `Security`
  (`Auto`, `StartTls`, `Tls`, `None`), `UserName`, `FromAddress` (not `From`: it clashes with the settings classes'
  `From(options)`), `FromName` (`SFE`). Server level, right `server.settings` (`SettingCatalog.IsServerKey`, prefix
  `mail.`). **Configuration only:** `Password` and `Folder` (where the server writes files is never set from the
  web, [settings-new-key](settings-new-key.md)).
- **Read at each message** from `SettingLayers.ServerLevel().Mail` (`MailSending`'s options function): a save applies
  to the next message, no restart.
- **`MailSettings.Errors` checks each value alone**: every save of any setting at any level validates every setting,
  so a rule like "host required with SMTP" would let a half-written configuration block every user's saves.
  Completeness is `MailOptions.Problem()` (a sentence, null when mail can go); `MailSending.IsOn` = a transport and no
  problem.
- **`Auto` never sends in clear:** TLS on 465, STARTTLS **required** on any other port (MailKit's own `Auto` falls
  back to plain text when STARTTLS isn't offered: a downgrade giving away the password). Plain only with `None`.
- **Failures** (`SmtpFailures.Of`) become `MailSendException` with `Permanent`: a refused login, a 5xx answer, a TLS
  handshake refused, STARTTLS missing are permanent; unreachable, 4xx, timeouts are not. The message is the server's
  answer as it gave it (the test mail of the administration page shows it). Connect 10 s, each answer 60 s
  (`OutboundPolicy`'s).
- **Queue** (`MailQueue`, `MailWorker` runs it): bounded channel of 100; `Enqueue` returns false (and logs, but not
  for mail off) when off, incomplete, full or stopping. Requests never wait for SMTP: the answer's time must not tell
  whether a mail went (password resets answer alike for every name). One message at a time, tried 3 times (after 10 s,
  then 1 min: `RetryDelays`, zero in tests), then an error line. Nothing on disk: messages left at stop are counted
  in the log and lost.
- **Messages** (`MailMessages.Build`): plain text + optional HTML, `Message-Id` on the sender's domain (MimeKit's
  default names this computer), `Auto-Submitted: auto-generated` (no holiday replies). Logs name the recipient, never
  the subject or body (codes).
- **Folder transport**: `.eml` files in `Folder` (content root relative), written as `.partial` then renamed, created
  owner-only (`SecretFiles.CreateNew`): they hold codes. The e2e reset (plan 3.3) reads them.
- **Password typed on the page** (`MailPassword`): `mail/smtp-password.txt` beside the setup code, protected with
  Data Protection purpose `Sfe.Mail.v1` (`IMailPasswordProtector` in Core, implemented in the Api as
  `ConnectionCredentials` is), owner-only. The configuration's `Password` wins (`MailPassword.Of`). Other keys (a
  restore elsewhere): reads as not set. Not in backups, never sent back.

## Password resets (plan 3.1)

- **`ResetCodes`** (Core/Access, memory): one code per account and `ResetKind` (`Console`, `Mail`), the same until it
  expires, used once (`Use` after what it allows worked), optionally tied to the security stamp (`Check` with a
  different stamp fails, `Issue` makes a new one). `AccountRecovery` keeps its console codes there too (refactoring
  commit apart, `recovery-code.txt` unchanged).
- **`MailResets`**: `RequestAsync(name)` mails the code (`AccountEmailNotices.PasswordReset`, 30 min, the same code
  again while it works) to an enabled local account with a confirmed address, as `Sfe:Mail:ResetFor` /
  `mail.resetFor` allows (`Everyone` default, `Users`, `Nobody`); false otherwise, for the logs only (callers answer
  alike, D2). `CompleteAsync(name, code, password)` goes through `UpdateUserAsync` (password rules, unlock, new
  stamp: sessions end, known devices forgotten), the second step untouched (D4). `IsOn` for the sign-in page (3.3).
- Eligibility is checked again at completion (disabled, address removed or `ResetFor` changed meanwhile: refused).
- **Routes** (plan 3.2, `PasswordResetEndpoints`, in the session-only `session` group, anonymous, sign-in rate
  limit): `POST session/password-reset` answers `{minutes}` at once for every name; `PasswordResetRequests` does the
  lookup and the mail after the answer (`Task.Run`, one at a time: a semaphore, or two quick asks both pass the
  per-name limit), `PasswordResetLimits` (a mail a minute, 5 an hour, per account: only names mailed are kept). Logs
  as `RecoveryNotices` (its own instance), never the code. `…/complete` (name, code, password): wrong codes go to
  `SignInThrottle` (name + address), success ends the session rows, mails `PasswordResetDone` to a confirmed address,
  answers 204 and **doesn't sign in** (the client signs in next: the second step is asked there, D4). The console
  recovery keeps `session/recovery[/complete]`.
- **Sign-in page** (plan 3.3): `SessionInfo.PasswordResetByMail` (= `MailResets.IsOn`, on `GET session`, which the page
  loads anyway) picks the link: "Reset the password" opens `sfe-password-reset` (`account/password-reset.component`),
  else the console recovery; "Other ways back in" goes from one to the other. After `complete`, the page signs in
  with the name and new password (`afterReset`), so the second step is asked there.
- **Link** (D3): `Sfe:PublicAddress` / `publicAddress` (a server setting, right `server.settings`, shown on
  System › E-mail since only mail uses it so far; http(s), no user, query or fragment: `PublicAddresses`), never the
  request's Host. The mail then adds `{address}/reset#u=<name>&c=<code>`; route `reset`
  is the sign-in page, which reads `#u`/`#c` whatever its path and takes them out of the address bar
  (`history.replaceState`). The fragment never reaches the server or a proxy log.
- **By an administrator** (plan 4.2, `AccountResetEndpoints`, `POST access/users/{id}/password-reset`, the rule of
  passwords, session-only): `byMail` → `MailResets.SendForAsync` (confirmed address and mail on; ResetFor not
  applied: it is about accounts asking themselves), else `HandOverAsync`: a `ResetKind.Handed` code, 24 h, tied to
  the stamp, answered once. `CompleteAsync` takes a `Mail` or a `Handed` code and needs only an enabled local account
  (the code could only be made for one). Client: `access/account-reset.component` in the editor (the link built on
  `document.baseURI`: the administrator's own address, never a request's), "Have a code from an administrator?" on
  both forms of the sign-in page (`codeGiven`).
- **e2e:** `scripts/server.mjs` turns on the folder transport (`paths.ts` `mailFolder`); `accounts.spec.ts` makes an
  account per device and run with an address, resets it by finger and reads the code from the `.eml` files.

## The page and its routes

- The E-mail sub-page is a settings tab (`mail`) with `sfe-mail-setup` under the panel (`admin-page.component.html`,
  `settings === 'mail'`): the status, the password, the test. It reads `GET api/mail` again whenever the form is
  loaded with nothing unsaved (after each save).
- `GET mail` (status: transport, `problem`, `password` = `none` / `page` / `configuration`, the folder's full path),
  `PUT` / `DELETE mail/password` (**session-only**: a token must not change whose account sends mail; security line),
  `POST mail/test` (`RequestLimits.TestMail`, 5 a minute per caller; sends now through `MailSending`, not the queue,
  and answers 200 `{sent, error}` with the server's sentence; a security line names the address and who asked). All
  `server.settings`. No `admin/` prefix exists in this API: the routes are `mail/…`.
- Exposure item `mail-without-tls` (Notice, External only): `Smtp` with `None` to a host that is not `localhost` /
  loopback; added by the exposure route (`ExposureCheck.MailItem`), as the second step's item is.
- `SmtpMailSender.CertificateCheck` (internal, init) replaces MailKit's certificate check: only the live tests set it
  (a pinned self-signed certificate).

## Gotchas

- `JsonStringEnumConverter<T>` on the enums; the API writes them camelCase (`startTls`): the client's select values
  must match.
- `FakeSmtpServer` is plain text only and advertises `AUTH PLAIN` without STARTTLS: tests set `Security = None`; the
  `Auto` test checks that nothing (no AUTH, no message) is sent to it. TLS is checked on real servers (Mailpit, plan
  1.2).
