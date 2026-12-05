# Name on the local network (mDNS, `sfe.local`)

Code: `src/Sfe.Api/LocalName/` (`LocalNameAnnouncer` the hosted service, `LocalNameGate` when, `MdnsSession` the run,
`MdnsResponder` the answers, `DnsReader`/`DnsWriter` the wire format, `UdpMdnsTransport` the socket, `MdnsNetwork`
the seam the tests replace), `Maintenance/InstallationSettings*.cs` (keys, `CheckLocalName`), `LocalNameView`;
client `account/installation-form.component.*`, `account/local-name-texts.ts`, `admin/exposure/exposure-texts.ts`.
Tests: `MdnsResponderTests`, `MdnsSessionTests`, `LocalNameGateTests`, `LocalNameInstallationTests`,
`ExposureCheckTests`, `installation-local-name.spec.ts`. User docs: `docs/administration/system.md#installation`.
Epic step QW4.2 (2026-12), after [qr-code](qr-code.md).

- **Settings:** `Sfe:LocalName:Enabled` (off by default) and `Sfe:LocalName:Name` (default `sfe`), keys of the
  installation file ([installation-page](installation-page.md)), read as words (`bool.TryParse`, like `Sfe:Mode`: a
  typo is off, never a stopped server). Read once at start: a change answers `restartRequired`. The page lowercases
  the name and drops a typed `.local`; one DNS label (RFC 1123: letters, digits, hyphens, 63 at most).
- **When (decided once, after `ApplicationStarted`, from Kestrel's addresses):** on, valid name, not in a container
  (`DOTNET_RUNNING_IN_CONTAINER`: multicast rarely leaves Docker's bridge), **External mode** (the spec said "Local
  mode only", but a Local server refuses every other device in `RequestGuard`: [server-modes](server-modes.md)), and
  a binding on a private IPv4 of this computer: a wildcard gives every card that is up, not loopback, multicast-capable
  and holds an RFC 1918 address (Hyper-V and WSL cards too); an IP binding its card; a host name or loopback, none.
  Otherwise `LocalNameState` says why (installation page, a warning in the log).
- **Own responder, no dependency** (~600 lines with the wire format): RFC 6762/6763 from the specifications only
  ([clean-room](../development/clean-room.md)). Answers A for `<name>.local` (the address of the card the query came
  in on, `IP_PKTINFO`), NSEC for AAAA/ANY (no IPv6, §6.1), DNS-SD `_http._tcp.local` (or `_https._tcp`) PTR → instance
  `SFE (<name>)`, SRV (port, host), an empty TXT, `_services._dns-sd._udp.local`; additionals per RFC 6763 §12;
  known-answer suppression (§7.1). TTL 120 for host records, 4500 for the others.
- **Who is answered:** queries whose source is on the receiving card's network (address and mask, §11); a source port
  other than 5353 gets a legacy unicast answer (id and question echoed, TTL ≤ 10, no cache-flush bit, §6.7); the QU
  bit an answer to the asker alone; otherwise multicast to 224.0.0.251:5353 (IP TTL 255).
- **Probing and conflicts:** 3 probes 250 ms apart (QU, proposed A in the authority section), then 2 announcements
  1 s apart; a goodbye (TTL 0) when SFE stops. A response from another address with a live record for our host or
  instance name, before or after, = **conflict**: a warning, state `conflict`, SFE keeps quiet (no `-2` renaming, no
  goodbye that would flush the other host's records). Simultaneous-probe tie-breaking (§8.2) is not done.
- **Socket:** one UDP socket on `0.0.0.0:5353`, `ReuseAddress` (shares the port with Windows' own mDNS and Avahi),
  joined to the group on each card; multicast loopback on, so the server's own resolver hears it. Sends pick the card
  with `IP_MULTICAST_IF` under a semaphore. Our own packets heard back are never a conflict.
- **Never stops the server:** `LocalNameAnnouncer.TryAnnounceAsync` catches everything (a `BackgroundService` that
  throws stops the host in .NET 8+). Receive errors are retried (10 in a row give up).
- **Security:** it tells the network SFE is there: one security warning at start naming the name, cards and address;
  the exposure check's notice `local-name` (with a link to the installation page) while announced or starting.
- **QR code:** `api/system/addresses` adds `http://<name>.local:<port>` **last** while announced (older Android
  phones don't resolve `.local`).
- **Tests never multicast:** every test server gets `FakeMdnsNetwork` (`ApiClients.CreateFactory`): one card
  192.168.1.20/24 and a `FakeMdnsTransport`. Trap: the test servers report appsettings.json's `http://*:5080` as
  their address, so with the real network a test that turned the setting on announced on the LAN.
- **Checked by hand (2026-12-05, Windows 11):** `Resolve-DnsName sfe-mdns-check.local -Type A` and `ping` answered
  with the card's address, NSEC in the additional section; a legacy unicast PTR query for `_http._tcp.local` got PTR,
  SRV (port), TXT, A, NSEC. `Resolve-DnsName` doesn't browse DNS-SD (PTR of `_http._tcp.local` → name error).
