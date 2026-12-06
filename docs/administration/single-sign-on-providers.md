# Single sign-on with your provider

This page shows how to set up SFE's [single sign-on](single-sign-on.md) with some common OpenID Connect providers,
and how to set up [proxy sign-in](proxy-sign-in.md) with Authelia or Authentik behind nginx, Traefik or Caddy. Each
section gives only what SFE needs. The provider's own documentation explains the rest of its setup.

> **Unchecked examples.** These examples were written from each provider's public documentation. They were not run
> against every provider and every version, and providers change their menus and defaults. If a name on the page
> doesn't match what you see, follow the provider's documentation, and use SFE's **Test the provider** button and the
> server's log to see what SFE received.

In the examples, SFE's public address is `https://files.example.com`, and the provider is at
`https://auth.example.com`. Replace both with your own addresses.

## What every provider needs

- **Redirect URI**: `https://files.example.com/api/session/sso/callback`. Copy it from **Address to register at the
  provider** on SFE's Single sign-on page. It is made from SFE's public address (System › Start-up), so set that first.
- **Flow**: the authorization code flow. SFE always uses PKCE with S256. If the provider gives the application a
  client secret, paste it on SFE's page. SFE sends it with HTTP Basic, or in the request's body when the provider
  accepts only that.
- **Scopes**: `openid profile email`, which is SFE's default. Add the scope that makes the provider send the groups,
  if it needs one.
- **Groups claim**: the name of the claim that lists the person's groups, usually `groups`. SFE reads it from the ID
  token or from the provider's user info. The claim must be a list of names, or one text with the names separated by
  spaces or commas.
- **`email_verified`**: **Link accounts by e-mail address** links a person only when the provider says that their
  address is verified (`email_verified: true`). If the provider doesn't send it, SFE never links by address.
- **A provider on your home network**: SFE calls the provider only over https, with a certificate that the server
  trusts, and only at public addresses. If the provider's address leads to this computer or your home network (for
  example `192.168.1.20`, or a container next to SFE), set `Sfe:SingleSignOn:AllowPrivateAddresses` to `true` in the
  server's configuration ([Configuration](../configuration.md#single-sign-on)).

## Authentik

1. In Authentik's admin interface, open **Applications › Providers** and make an **OAuth2/OpenID Provider**.
2. Choose the **Confidential** client type, and add the redirect URI above under **Redirect URIs/Origins**.
3. Keep the scope mappings `openid`, `email` and `profile`. Authentik's `profile` mapping also sends the person's
   groups in the `groups` claim.
4. Make an **Application** that uses this provider. Its slug is part of the issuer address.
5. On SFE's page, fill in:
   - **Issuer address**: `https://auth.example.com/application/o/<application slug>/`, as the provider's page shows it
     under **OpenID Configuration Issuer**.
   - **Client id** and **Client secret**: from the provider's page.
   - **Groups claim**: `groups`.
6. Check what Authentik sends in `email_verified` before you turn on **Link accounts by e-mail address**. Depending
   on the version and the mapping, it may send `false` for every address.

## Authelia

Authelia's clients are set in its configuration file, under `identity_providers.oidc.clients`. This is an example
for SFE (unchecked; the names are those of Authelia 4.38 and later):

```yaml
identity_providers:
  oidc:
    clients:
      - client_id: 'sfe'
        client_name: 'SFE'
        # The digest of the secret that you paste on SFE's page (see Authelia's documentation on client secrets).
        client_secret: '$pbkdf2-sha512$...'
        public: false
        authorization_policy: 'two_factor'
        require_pkce: true
        pkce_challenge_method: 'S256'
        redirect_uris:
          - 'https://files.example.com/api/session/sso/callback'
        scopes: ['openid', 'profile', 'email', 'groups']
        response_types: ['code']
        grant_types: ['authorization_code']
        token_endpoint_auth_method: 'client_secret_basic'
```

On SFE's page, fill in:

- **Issuer address**: Authelia's own address, `https://auth.example.com`.
- **Client id**: `sfe`, and **Client secret**: the secret itself, not its digest.
- **Scopes**: `openid profile email groups`.
- **Groups claim**: `groups`.

Recent versions of Authelia put few claims in the ID token and the rest in the user info. SFE reads both, so this
works either way.

## Keycloak

1. In the realm that holds your users, open **Clients** and create a client of the type **OpenID Connect**.
2. Turn on **Client authentication** and the **Standard flow**. Turn off the flows that SFE doesn't use (implicit
   flow, direct access grants).
3. Add the redirect URI above to **Valid redirect URIs**.
4. To send groups: open the client's dedicated scope (**Client scopes › sfe-dedicated**), add a mapper **By
   configuration › Group Membership**, name its token claim `groups`, and turn off **Full group path** so that the
   names don't start with `/`.
5. On SFE's page, fill in:
   - **Issuer address**: `https://auth.example.com/realms/<realm>`.
   - **Client id**: the client's id, and **Client secret**: from the client's **Credentials** tab.
   - **Groups claim**: `groups`.

Keycloak sends `email_verified` from each user's **Email verified** switch.

## Pocket ID

Pocket ID signs people in with passkeys only.

1. In Pocket ID's administration, open **OIDC Clients** and add a client for SFE.
2. Add the redirect URI above to its callback URLs. Pocket ID shows the client id and the client secret. A public
   client (with PKCE and no secret) works too, because SFE always uses PKCE.
3. To send groups, make user groups in Pocket ID and allow them for the client if you want to limit who can sign in.
4. On SFE's page, fill in:
   - **Issuer address**: Pocket ID's own address, `https://auth.example.com`.
   - **Client id**, and **Client secret** if there is one.
   - **Scopes**: `openid profile email groups`, and **Groups claim**: `groups`.

## Zitadel

1. In a project, add an application of the type **Web**, with the authentication method **Code** (a client secret)
   or **PKCE** (no secret).
2. Add the redirect URI above to its redirect URIs.
3. On SFE's page, fill in:
   - **Issuer address**: your instance's address, such as `https://<instance>.zitadel.cloud` or your own domain.
   - **Client id**, and **Client secret** if there is one.

Zitadel sends a person's roles in the claim `urn:zitadel:iam:org:project:roles`, which is an object, not a list of
names. SFE can't read groups from that claim, so leave **Groups claim** empty, or add a `groups` claim with a list of
names through one of Zitadel's actions (unchecked).

## Google

1. In the Google Cloud console, open **APIs & Services › Credentials**, and create an **OAuth client ID** of the type
   **Web application**.
2. Add the redirect URI above to **Authorized redirect URIs**. Google shows the client id and the client secret.
3. On SFE's page, fill in:
   - **Issuer address**: `https://accounts.google.com`.
   - **Client id** and **Client secret**.
   - Leave **Groups claim** empty: Google doesn't send groups.

Every Google account can sign in at Google, so **don't turn on Create accounts at the first sign-in** unless the
OAuth consent screen is limited to your organisation (a Google Workspace app of the **Internal** type). Otherwise
anyone with a Google account would get an SFE account. Google sends `email_verified`, so linking by e-mail address
works.

## Proxy sign-in with forward auth

With [proxy sign-in](proxy-sign-in.md), the proxy asks Authelia or Authentik whether the person has signed in, and
then sends the request to SFE with headers that name the person. The examples below show only the lines that matter
to SFE. The rest of each proxy's setup (the sign-in server's own site, https, the forwarding headers) is in the sign-in
server's documentation and in [Putting SFE on the internet](internet.md).

In every case:

- Add the proxy's address to `Sfe:Security:TrustedProxies` in SFE's configuration, and restart SFE.
- On SFE's Proxy sign-in page, use the header names of your sign-in server:

  | Sign-in server | User header | E-mail header | Name header | Groups header |
  |---|---|---|---|---|
  | Authelia | `Remote-User` | `Remote-Email` | `Remote-Name` | `Remote-Groups` |
  | Authentik | `X-authentik-username` | `X-authentik-email` | `X-authentik-name` | `X-authentik-groups` |

- **Sign-out address**: Authelia's address followed by `/logout` (`https://auth.example.com/logout`). For Authentik,
  the outpost's sign-out address is `https://files.example.com/outpost.goauthentik.io/sign_out` (unchecked).

### nginx

With Authelia (unchecked). The `auth_request` lines are those of Authelia's nginx guide. SFE needs the four
`proxy_set_header` lines, which pass on the headers that Authelia returned, so that a visitor can't send their own:

```nginx
location / {
    auth_request /internal/authelia/authz;
    auth_request_set $user   $upstream_http_remote_user;
    auth_request_set $groups $upstream_http_remote_groups;
    auth_request_set $name   $upstream_http_remote_name;
    auth_request_set $email  $upstream_http_remote_email;

    proxy_set_header Remote-User   $user;
    proxy_set_header Remote-Groups $groups;
    proxy_set_header Remote-Name   $name;
    proxy_set_header Remote-Email  $email;

    proxy_pass http://sfe:8080;
}
```

With Authentik's outpost, the variables come from `$upstream_http_x_authentik_username` and the other
`X-authentik-*` headers, and the `proxy_set_header` lines set `X-authentik-username` and the others (unchecked).

### Traefik

With Authelia (unchecked). The middleware's `authResponseHeaders` copies Authelia's headers into the request, and
replaces any header of the same name that the visitor sent:

```yaml
http:
  middlewares:
    authelia:
      forwardAuth:
        address: 'http://authelia:9091/api/authz/forward-auth'
        trustForwardHeader: true
        authResponseHeaders:
          - 'Remote-User'
          - 'Remote-Groups'
          - 'Remote-Email'
          - 'Remote-Name'
```

With Authentik's outpost, the address is `http://authentik-outpost:9000/outpost.goauthentik.io/auth/traefik`, and
`authResponseHeaders` lists `X-authentik-username`, `X-authentik-groups`, `X-authentik-email` and
`X-authentik-name` (unchecked).

### Caddy

With Authelia (unchecked). `copy_headers` copies Authelia's headers into the request:

```caddy
files.example.com {
    forward_auth authelia:9091 {
        uri /api/authz/forward-auth
        copy_headers Remote-User Remote-Groups Remote-Email Remote-Name
    }
    reverse_proxy sfe:8080
}
```

With Authentik's outpost, `forward_auth` goes to `http://authentik-outpost:9000` with
`uri /outpost.goauthentik.io/auth/caddy`, and `copy_headers` lists `X-authentik-username`, `X-authentik-groups`,
`X-authentik-email` and `X-authentik-name` (unchecked).

### Checking it

Open SFE's Proxy sign-in page through the proxy. Under **This page's request**, SFE shows the address that the
request came from, whether it is a trusted proxy, and the person, e-mail address, name and groups that the headers
named. If the address isn't a trusted proxy, add it to `Sfe:Security:TrustedProxies`. If the proxy named nobody,
check the header names on both sides.
