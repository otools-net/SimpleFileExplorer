# Signing in

Everyone signs in, or browses as a visitor where a space allows it. Each account only gets the
[rights](../reference/rights.md) its groups give it: what you may not do is hidden.

## The sign-in page

![The sign-in page](../images/login-page.png)

Enter your name and password (names ignore case).

- **Keep me signed in on this device** keeps the session for 30 days without use (`Sfe:Security:SessionDays`); otherwise it ends with
  the browser.
- Five wrong passwords in a row to an account from one address make that address wait 15 minutes before trying that
  account again; you can still sign in from elsewhere. Each address may try 10 times a minute. The account itself is
  locked only after 50 wrong passwords from all addresses together.
- A browser you signed in with before is **known** to your account (a cookie that lasts a year from your last
  sign-in): strangers' wrong passwords never lock it out, neither the account's lock nor their addresses' waits; its
  own five wrong passwords make it wait as any address would. A new password or **Sign out everywhere** forgets it.
- A new password, a disabled account or a deleted one ends its sessions at once, on every device.
- With a [second step](../administration/my-account.md#second-step-at-sign-in), the page then asks for the code of
  your authenticator app, or one of your recovery codes. Wrong codes count as wrong passwords. If you have
  [passkeys](../administration/my-account.md#passkeys), the page shows **Use a passkey** instead, or as well.
- When at least one account has a passkey, the page also shows **Sign in with a passkey**. Click it, and choose your
  passkey in the browser's window: you don't type a name or a password, and SFE doesn't ask for a second step,
  because your device checks your fingerprint, your face or its PIN. Each passkey sign-in counts as two of the ten
  tries that an address has each minute. Passkeys work only on pages whose address starts with `https`, or at
  `localhost` on the server's own computer.
- If an administrator set your password and asked you to choose your own, the page **Choose a new password** opens
  after you sign in. Type the password that you were given, then your new password twice. Until you change it, SFE
  opens nothing else. Programs that use an access token are not stopped.
- When a space lets visitors in without an account, the page offers a button to browse it without signing in.
- When an administrator turned on [single sign-on](../administration/single-sign-on.md), the page also shows a
  button such as **Sign in with Authentik**. It takes you to the provider's own sign-in page, and the provider sends
  you back to SFE once you are signed in. The provider asks for its own second step, so SFE doesn't ask for its
  code. **Keep me signed in on this device** applies to this sign-in too. If the provider's sign-in fails, the page
  says why.
- When SFE is behind a proxy that signs you in itself (an administrator turned on
  [proxy sign-in](../administration/proxy-sign-in.md)), you don't see SFE's sign-in page: once you have signed in at
  the proxy, SFE opens for you. **Sign out** in SFE also opens the proxy's sign-out page, if the administrator set one.

### Locked out, or forgot the password

![Resetting a forgotten password by e-mail](../images/login-reset.png)

If the server sends e-mail, the link under the form is **Reset the password**. Type the name of your account and
click **Send a code by e-mail**. If the account has a confirmed e-mail address
([My account › E-mail](../administration/my-account.md#e-mail)), SFE sends a code to it. The page says the same thing
for every name, so it doesn't tell anyone which accounts exist. Type the code and a new password twice, then click
**Set the password and sign in**. The code works once, for 30 minutes. If the server knows its own address, the
message also has a link that opens this form with the name and code already filled in.

The reset unlocks the account and signs it out everywhere, and SFE sends a message about it to the account's address.
Then SFE signs you in with the new password. If your account has a second step, the page still asks for its code.
An administrator chooses which accounts can do this on [System › E-mail](../administration/system.md#e-mail).

![Recovering an administrator's account](../images/login-recover.png)

If an administrator gave you a reset code, click **Have a code from an administrator?** on either form, then type
your name, the code and a new password twice.

If your account has no address, click **Other ways back in**. If the server doesn't send e-mail, the link under the
form is **Recover the account**. This way is for server administrators: SFE shows a one-time code where it runs (its
console window, or `recovery-code.txt` in its data folder for a service), and that code with a new password unlocks the
account and signs you in; your other sessions end. Other accounts: ask an administrator to unlock them or set a new
password. Details: [First start](../first-start.md#locked-out-or-lost-administrator-password).

## The ⋮ menu

![The ⋮ menu](../images/main-menu.png)

The ⋮ button at the top right holds:

- who is signed in, and the space you are in: click your name to open **My account** (your settings, password
  and [access tokens](../administration/my-account.md#access-tokens) for your programs);
- **Scan this folder** and **Remove from index…** ([Scanning](scanning.md));
- your other spaces, if you have several: picking one switches to it (and reloads the page);
- **Dashboard** ([the dashboard](browsing.md#dashboard)): your home folder, quick links and storage at a glance;
- **Library health** ([Library health](library-health.md)): searches that find temporary files, empty files, media
  that can't be read and the biggest files, each with the number of files that it finds;
- **Administration** ([the administration page](../administration/README.md)): settings, tags, duplicates, accounts,
  tasks, and **My account** (your settings, password and access tokens);
- **Help** ([the help](help.md)): these pages, in a new tab;
- **Command palette…**, which finds a folder, an action or a page of the administration by its name, and
  **Keyboard shortcuts**, which lists the keys that you can use on the page ([Keyboard](keyboard.md));
- **Full screen**, which shows the page full screen or leaves it;
- **Open on your phone…**, which shows a QR code of the page that you are on. Scan it with your phone's camera to
  go on there, at the same folder, search or file. The phone must reach the same address, so the code isn't shown
  when the page's address is `localhost`;
- **Install SFE**, when the browser offers to install SFE as an app, and in Safari on an iPhone or an iPad
  ([Phones and the installed app](phones.md));
- **Sign out** (or **Sign in** for a visitor, whose name shows as **Visitor**);
- the version of SFE, at the bottom.

Each entry shows only with its right.

### The network folder indicator

![The ⋮ button and menu while the network folder doesn't answer](../images/main-menu-keep-alive.png)

While [keep alive](../administration/keep-alive.md) pings the library folder of the space, a mark on the ⋮ button
says how it goes, and a line at the top of the menu says it in words:

- a small **green dot**: the network folder answers (**Network folder answering**);
- a yellow **!**: it didn't answer the last ping (**Network folder not answering**); files may not open until the
  connection comes back.

There is no mark while keep alive is off. With the right `settings.keepAlive`, the line opens
**Administration › Keep alive**, which says which folder and why. The mark changes by itself, without reloading.

### When the server doesn't answer

![The ⋮ button and menu while the server doesn't answer](../images/main-menu-server-lost.png)

When the connection to the server is lost (the server stopped, or the network is down), the ⋮ button shows a yellow
**!** after about ten seconds, for everyone, and the menu says **Server not answering**. Meanwhile changes made
elsewhere don't show and actions may fail. The mark goes away by itself once the server answers again, and the folder
you are viewing is read again.
