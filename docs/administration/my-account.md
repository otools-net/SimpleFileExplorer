# My account

**Administration › My account**: your own preferences, your password, your e-mail address, the second step at
sign-in, your passkeys and your access tokens. It is the only section an account without any right to change something sees. Clicking your name at the top of the ⋮ menu opens it directly.

## Settings

![My account › Settings](../images/admin-account-preferences.png)

Your own settings, used instead of the space's. The server keeps them, so they follow you on every device you sign in on.
A setting locked by the space or the server can't be changed here. Right: `account.preferences`.

They include the theme (and **This browser's theme**, kept in this browser only), the start page, items and results
per page, pictures per folder, the display of resolutions, durations and HR/LR marks, the player's jump and loop, play on hover (videos
and animated images), searches remembered, tags per sidebar section, and how [text files read](../user-guide/text-files.md#reading-settings)
(also saved from the reading settings with **Save as my default**). Each has the same meaning as on the
[Interface](interface.md), [Playback](playback.md), [Thumbnails](thumbnails.md), [Trickplay](trickplay.md#settings)
and [Tags](tags.md#settings) pages.

## Password

![My account › Password](../images/admin-account-password.png)

Changes your password (right `account.password`): your current one, then the new one twice, and **Change the password**.
Your other sessions (other browsers and devices) end, and the links you gave to external players stop working.

### Sessions

Under **Sessions** (right `account.sessions`), the browsers and devices signed in to your account, the last used
first: which browser, from which address, when it was last used. **End** signs one of them out; this browser is
marked **This browser** (sign out from the ⋮ menu instead). When your account signs in from an address none of your
other sessions came from, each of your browsers says so once, at its next load: "New sign-in to your account from
…", with a link here. Not you? End that session, or sign out everywhere and change your password. **Sign out everywhere** ends your sessions on every other
browser and device at once, without changing the password: use it after signing in on a computer that isn't yours,
or when a device is lost. This browser stays signed in. The links you gave to external players stop working; your
[access tokens](#access-tokens) don't (revoke them on their page).

A new password needs at least 8 characters, 12 for an administrator (a server administrator, or a member of a
space's Administrators group), and may be neither one of the 10 000 most used passwords nor the account's name:
guessers try those first. A password set before these rules still works; signing in with one that breaks them shows
a notice asking you to change it, with a link here.

## E-mail

![My account › E-mail](../images/admin-account-email.png)

SFE sends the messages about your account to your e-mail address, such as the code that resets a forgotten
password, and a notice when the address changes. This page needs the right `account.password`.

To add an address or change it, click **Add an address…** or **Change…**. Type the new address and your current
password, then click **Send a code**. SFE mails a code to the new address. Type the code under **Code from the
message** and click **Confirm** within 15 minutes. Until you confirm it, your address stays as it was, and SFE sends
nothing else to the new address. You can ask for a new code once a minute. When your address changes, SFE sends a
message about it to the old address.

To remove your address, click **Remove…** and type your password. If you have no address, only an administrator can
reset a forgotten password.

This page works only if the server sends e-mail ([System › E-mail](system.md#e-mail)). If it doesn't, an
administrator can set your address in your account's editor ([Accounts](spaces-and-accounts.md#accounts)). The same
is true for an account that comes from a sign-in directory. Wrong passwords and wrong codes count as failed sign-ins.
After too many of them, you must wait a few minutes before you try again.

## Second step at sign-in

![Turning the second step on](../images/admin-account-second-step.png)

Also called two-factor authentication (2FA) or TOTP (right `account.password`). **Turn on…** asks, after the
password, for a six-digit code from an authenticator app on your phone (Aegis, Google Authenticator, 1Password,
Bitwarden…): a stolen or guessed password is then no longer enough. Scan the QR code with
the app (or type the key into it), type the code it shows, and **Turn it on**. SFE then shows ten **recovery codes**,
once: keep them somewhere safe, away from the phone; each one signs you in once if you lose the app. **Turn off…**
needs your password and a code (or a recovery code).

A server may require it (`Sfe:Security:RequireSecondStep`, for administrators or everyone): an account concerned
without one is taken, right after its password, to a page turning it on, and reaches nothing else until it does.

Lost the phone and the recovery codes? An administrator resets your second step in your account's editor
([Accounts](spaces-and-accounts.md#accounts)). They can ask you to set up a new one: then, after your password, SFE
opens the page that turns it on, and nothing else until you do. A server administrator can also recover through the
console ([Locked out](../first-start.md#locked-out-or-lost-administrator-password)), which turns it off too. Programs using an
[access token](#access-tokens) and the fast sign-in link of the computer SFE runs on don't ask for it.

## Passkeys

![The passkeys of an account](../images/admin-account-passkeys.png)

A passkey signs you in with your phone, your computer or a security key, without your password. Your device keeps
the passkey and asks for your fingerprint, your face or its PIN before it uses it. SFE keeps only the passkey's public
key, so nobody can sign in with what SFE stores. This page needs the right `account.password`.

To add a passkey, type a name that tells you which device holds it (for example **Phone**), type your current
password, and click **Add a passkey**. The browser then asks where to save the passkey: on this device, on your phone
(it shows a QR code), or on a security key. You can have up to 20 passkeys. **Rename** gives a passkey another name.
**Remove** asks for your password, and then that passkey no longer signs you in. The list says when each passkey was
added and when it was last used.

Once you have a passkey, it is also your [second step](#second-step-at-sign-in): after your password, the sign-in page
asks for one of your passkeys, or for the code of your authenticator app if you also have one. A passkey also meets a
second step that the server requires.

Passkeys work only when SFE is opened with an address that starts with `https`, at the address that the
administrator set as SFE's public address (**System › Start-up**). On the server's own computer, they also work at
`localhost`. Elsewhere, the page says why you can't add one. Passkeys are only for accounts that have a password in
SFE: an account that comes from a sign-in directory or a single sign-on provider signs in there.

If you lose every device that holds your passkeys, an administrator can reset your second step in your account's
editor. The reset removes your passkeys and the authenticator app's code. The console recovery of a server
administrator removes them too.

## Share links

This page lists two kinds of links: the public links that you made for people without an account, and the links that
you gave to external players.

**Public links** are the links that you made with **Share…**. Each one shows what it gives, whether it still works,
how many times people opened it, and how many downloads they made. **Copy link**, **Change…** and **End** act on one
link. [Sharing](../user-guide/sharing.md#managing-your-links) describes them.

**Links to external players**:

![My account › Share links](../images/admin-account-links.png)

The links you gave to [external players](playback.md#player) (VLC, Infuse…) that still work, newest first, each with
**Revoke**: the player can no longer open the file with it. Links end by themselves when they expire
(`Player:LinkLifetimeMinutes`), and all of them when you change your password or sign out everywhere. An
administrator can revoke every link an account gave, from its editor in [Accounts](spaces-and-accounts.md#accounts).
Links made before SFE 2.0 aren't listed; they work until they expire.

## Connections

Your own connections to storage outside the libraries (Dropbox, Google Drive, Nextcloud, WebDAV, SFTP, FTP), seen only by you:
[Connections](connections.md#adding-a-connection).

## Access tokens

![My account › Access tokens](../images/admin-account-tokens.png)

A token lets a program or a script of yours call SFE's [API](../reference/api.md) as you, without your password
(right `account.tokens`, which only the Administrators group has by default). The list shows each token's name and
first characters, the library it works in, its rights, and when it was made, expires and was last used.

- **New token**: a name saying what it is for, how long it lives (at most what the server allows), one library or every
  library of yours, and every right of yours or only those you tick. **Create** shows the token **once**: copy it with
  **Copy** and keep it where the program reads it. SFE keeps only a fingerprint of it; a lost token is revoked and
  replaced.

  ![A new token, shown once](../images/token-secret.png)

- **Revoke** ends a token at once: the programs using it are refused from then on. **Revoke all** ends every token of
  yours.
- A token acts as your account: it never does more than you may do now, and a disabled or deleted account ends its
  tokens. Changing your password does **not** end them (as on other services): revoke them if they may have leaked.
- While the server has tokens switched off (**Spaces & accounts › Token settings**), no token can be made and those
  made are refused; they work again once tokens are switched back on.
- A token can't sign in, change a password, make other tokens or open the setup and installation pages: those stay
  with your session.

How a program sends its token, with examples in curl and PowerShell:
[Calling with a token](../reference/api.md#calling-with-a-token).
