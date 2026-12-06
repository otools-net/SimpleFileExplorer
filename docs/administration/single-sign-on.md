# Single sign-on

With single sign-on, people sign in to SFE with an account that they already have at an OpenID Connect provider,
such as Authentik, Authelia, Keycloak, Pocket ID, Zitadel or Google. The provider checks their password and their
second step, and then sends them back to SFE. The page is under **Administration › System › Single sign-on**, and
it is for server administrators (right `server.settings`).

![Administration › System › Single sign-on](../images/admin-system-single-sign-on.png)

Single sign-on is off until a server administrator turns it on. The password form always stays on the sign-in page,
so a server administrator can always sign in with a password, even when the provider can't be reached.

## Before you start

- SFE must have its **public address**, which is the address that people type in their browser
  (`https://files.example.com/`). Set it under [System › Start-up](system.md). The provider sends people back to an
  address that SFE makes from it.
- SFE calls the provider only over https, and only at public addresses. If the provider runs on your home network
  (for example Authentik in Docker, or a name that points at a `192.168.x.x` address), set
  `Sfe:SingleSignOn:AllowPrivateAddresses` to `true` in the server's configuration ([Configuration](../configuration.md#single-sign-on)).
  This setting can't be changed on the web page, because it decides which computers the server may be asked to
  contact.
- Single sign-on isn't offered in Local mode: on a server that only this computer may use, administrators sign in with a
  password.

## Setting up the provider

The steps below are the same for every provider. What to click at Authentik, Authelia, Keycloak, Pocket ID, Zitadel
and Google is in [Single sign-on with your provider](single-sign-on-providers.md).

1. At the provider, make an application (it may be called a client) of the kind **OpenID Connect**, with the
   **authorization code** flow.
2. On SFE's page, copy the **Address to register at the provider** and paste it into the application's redirect URI
   field. It looks like `https://files.example.com/api/session/sso/callback`.
3. Copy the provider's **issuer address** and the application's **client id** into SFE's settings. The issuer
   address usually ends with the application's name, as in `https://auth.example.com/application/o/sfe/`.
4. If the provider gave the application a **client secret**, paste it into **Client secret** and click **Save
   secret**. SFE keeps the secret protected on the server and never shows it again. If the provider made a public
   client, leave the secret empty.
5. Type the provider's name in **Provider's name**. The sign-in page then shows **Sign in with** and that name.
6. Tick **Offer single sign-on** and click **Save**.
7. Click **Test the provider**. SFE reads the provider's details and keys, and lists each check that passed. If a
   check fails, the page says which one and why.
8. Open SFE in a private window and click the new button on the sign-in page to try the whole sign-in.

## Accounts

When a person signs in with the provider for the first time, SFE looks for their account in this order:

1. The SFE account that is already linked to this person at this provider.
2. If **Link accounts by e-mail address** is on: the one account that has the same confirmed e-mail address. SFE
   links the accounts only when the provider says that the address is verified. SFE never links a server
   administrator this way, and it doesn't link anyone when several accounts share the address. A linked account
   keeps its password, so its owner can still sign in with either.
3. If **Create accounts at the first sign-in** is on: a new account. Its name is the person's user name at the
   provider, or the start of their e-mail address. When that name is taken, SFE adds a number to it (`ann-2`). The
   new account has no password, and its name and e-mail address follow the provider at each sign-in.

If none of these finds an account, the sign-in page says that the account isn't linked, and the person asks an
administrator. To stop a person from signing in, disable their account under
[Spaces & accounts](spaces-and-accounts.md).

A new account is in no space until a group gives it one. Give it a space by mapping a group (below), or add the
account to a group yourself.

## Groups

To let the provider decide who is in a group, fill in **Groups claim** with the name of the claim in which the
provider lists the person's groups (usually `groups`). Some providers send this claim only when SFE asks for an
extra scope: add it to **Scopes**.

Then open a group of a space (Spaces & accounts › Groups) and type the provider's group in its **Directory group**
field. At each sign-in, SFE adds the person to that group when the provider lists the group, and removes them when
it doesn't. Groups without a directory group don't change. The provider never makes anyone a server administrator.

## The second step

People who sign in with the provider don't get SFE's own second step at sign-in, because the provider asks for its
own. Turn on two-factor authentication at the provider. A linked account that signs in with its SFE password still
needs SFE's second step, if it has one or if the server requires one.

## What to know

- Whoever controls the provider, or a person's account there, can sign in to the SFE accounts that are linked to it.
- Signing out of SFE doesn't sign you out of the provider, and signing out of the provider doesn't sign you out of
  SFE.
- An account that is removed at the provider keeps its SFE sessions until they end. Disable the account in SFE to end
  them at once.
- The server's log has a line for each sign-in with the provider, and for each refusal with the reason.
