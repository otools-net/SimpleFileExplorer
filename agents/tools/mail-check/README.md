# Mail check with real SMTP servers

The suites never call an SMTP server (`FakeSmtpServer`: plain text, no TLS). Two checks with real ones
([mail](../../docs/features/mail.md)):

## Automated: three Mailpit servers in Docker (`run.sh`)

```sh
bash agents/tools/mail-check/run.sh          # Git Bash; Docker Desktop started first
bash agents/tools/mail-check/run.sh --keep   # leaves the servers up (then: docker compose -f … down)
```

- Makes once (in `%TEMP%/sfe-mail-keys`) a self-signed certificate for `localhost` with openssl.
- Starts **Mailpit** (`axllent/mailpit:v1.33.1`) three times: STARTTLS required on `localhost:2525`, TLS from the
  start on `2465`, no encryption on `2526`; each signs in `ann` / `pass-word-1` and shows its messages on
  `http://localhost:8025` (8026, 8027), the API the tests read. 128 MB of memory each, nothing kept after `down`.
- Runs `MailLiveTests` (Sfe.Tests, category `LiveMail`) through `run.mjs`: STARTTLS and TLS deliver, a wrong
  password is refused for good, the certificate is refused without the pin (SFE checks certificates), a plain server
  is refused by **By the port** and used with **None**. About a minute and a half. Inconclusive without
  `SFE_TEST_MAIL_CERT`, so **never in CI**.
- The tests trust the self-signed certificate by pinning it (`SmtpMailSender.CertificateCheck`, internal, null in the
  app): only chain errors are forgiven, the host name is still checked.
- Afterwards, free the machine: `docker image rm axllent/mailpit:v1.33.1`, `docker desktop stop`, `wsl --shutdown`.
- First run (2026-12-01): all five passed.

## By hand, before a release

On a scratch install ([running-the-app](../../docs/environment/running-the-app.md)), Administration › System ›
E-mail, with at least one real provider; note the date and providers in the release's notes.

- [ ] Gmail (`smtp.gmail.com`, 587, an app password): the test message arrives, from the sender's address.
- [ ] Outlook.com or another provider on 465 (TLS): the test arrives.
- [ ] A wrong password: the error is the provider's own sentence.
- [ ] The router's or a NAS's relay on 25 with **None**: arrives; the exposure check (External mode) mentions it.
- [ ] The server's log: no password in any line; the security log names who set the password and asked a test.
