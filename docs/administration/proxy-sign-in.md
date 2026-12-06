# Proxy sign-in

Some reverse proxies sign people in themselves before they let them reach an app: Authelia, Authentik's proxy outpost,
and other "forward auth" setups with nginx, Traefik or Caddy. After the person has signed in, the proxy sends each of
their requests to SFE with a header that names them, such as `Remote-User: ann`. With proxy sign-in, SFE believes
that header and signs the person in. The page is under **Administration › System › Proxy sign-in**, and it is for
server administrators (right `server.settings`).

![Administration › System › Proxy sign-in](../images/admin-system-proxy-sign-in.png)

Proxy sign-in is off until a server administrator turns it on. Whoever can send the header to SFE can sign in as
anyone, so SFE believes the header only from the proxies that you name, and only when the request comes straight from
one of them.

If your sign-in server also speaks OpenID Connect (Authelia, Authentik and most others do), [single
sign-on](single-sign-on.md) is the safer choice: SFE checks the provider's signed answer itself, and nothing depends on
the network between the proxy and SFE. Examples for both are in
[Single sign-on with your provider](single-sign-on-providers.md).

## Before you start

- **Name the proxy.** Add the proxy's address to `Sfe:Security:TrustedProxies` in the server's configuration
  ([Configuration](../configuration.md#proxy-sign-in)), then restart SFE. Name the proxy's own address, such as
  `172.20.0.5`, rather than a whole network: every computer in a trusted network could sign in as anyone. A proxy on
  the same computer as SFE counts only when you name `127.0.0.1` (or `::1`).
- **Let people reach SFE only through the proxy.** SFE ignores the header in requests from any other address, but it
  is safer still when SFE's own port can't be reached from the network. In Docker, don't publish SFE's port: put SFE
  and the proxy on the same Docker network.
- **Make the proxy remove the header** from the requests that it receives, so that a visitor can't send their own.
  Authelia's and Authentik's examples do this, because they set the header from the sign-in server's answer.
- Proxy sign-in isn't offered in Local mode: on a server that only this computer may use, administrators sign in with
  a password.

## Setting it up

1. Set up the proxy so that it signs people in before it sends requests to SFE, and so that it passes the user header
   on. Examples for nginx, Traefik and Caddy are in [Single sign-on with your
   provider](single-sign-on-providers.md#proxy-sign-in-with-forward-auth).
2. On SFE's page, type the name of the header in **User header** (`Remote-User` for Authelia,
   `X-authentik-username` for Authentik). Fill in the e-mail, name and groups headers if the proxy sends them.
3. Tick **Sign in people that the proxy names** and click **Save**.
4. Open SFE's page through the proxy and look at **This page's request**. It shows the address that the request came
   from, whether that address is a trusted proxy, and the person that the headers named. Click **Check again** after
   each change.
5. Open SFE through the proxy in a private window: once you sign in at the proxy, SFE opens without its own sign-in
   page.

## Accounts

When the proxy names a person for the first time, SFE looks for their account in this order:

1. The SFE account that is already linked to this name at the proxy.
2. The account with the same name (names ignore case). SFE links them, so the account stays linked even if it is
   renamed later.
3. If **Create accounts at the first visit** is on: a new account with that name. It has no password, and its name
   and e-mail address follow the headers.

If none of these finds an account, SFE doesn't sign the person in, and the server's log says why. **A server
administrator is never signed in by the header**, not even when the names match: server administrators sign in with
their password. To stop a person from signing in, disable their account under
[Spaces & accounts](spaces-and-accounts.md).

A new account is in no space until a group gives it one. Give it a space by mapping a group (below), or add the
account to a group yourself.

## Groups

To let the proxy decide who is in a group, fill in **Groups header** with the header in which the proxy lists the
person's groups (`Remote-Groups` for Authelia, `X-authentik-groups` for Authentik). The groups can be separated by
commas or by the `|` sign. Then open a group of a space (Spaces & accounts › Groups) and type the proxy's group in its
**Directory group** field. When SFE signs the person in, it adds them to that group if the header lists the group,
and removes them if it doesn't. Groups without a directory group don't change. The header never makes anyone a server
administrator.

## Sessions

- SFE opens a session in the browser when the proxy first names the person. The session lasts while the browser is
  open, and it counts only on requests in which the proxy names the same person.
- If another person signs in at the proxy in the same browser, SFE ends the first person's session and signs the new
  person in.
- A session that someone opened with SFE's password form stays as it is, whoever the proxy names.
- People who sign in through the proxy don't get SFE's own second step, because the proxy asks for its own. Turn on
  two-factor authentication at the proxy's sign-in server.
- Access tokens and the network drive (WebDAV) don't use the header: they keep working with their token, whether the
  proxy sends the header or not.

## Signing out

When a person signs out of SFE, they are still signed in at the proxy, which names them again at the next request.
Fill in **Sign-out address** with the page that signs people out of the proxy (for Authelia, its address followed by
`/logout`). SFE then opens that page after signing the person out.

## What to know

- Whoever controls the proxy, or can reach SFE from a trusted address, can sign in as any account that isn't a server
  administrator.
- The **exposure check** (Administration › Overview) says when proxy sign-in is on, and warns when no proxy is named
  or when a whole network is trusted.
- The server's log has a line for each sign-in by the proxy, each refusal with the reason, and requests from other
  addresses that carried the header (at most one line every 10 minutes).
