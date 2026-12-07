# Webhooks

A webhook lets another program know what happens in a space. When one of the webhook's events happens, SFE sends a
short JSON message to the webhook's address. The program at that address, the receiver, can then act on it: Home
Assistant can turn on a light when the photos of a phone arrive, ntfy can send a notice to your phone when a scan
fails, and n8n can start a workflow.

You manage the webhooks of a space under **Administration › Background tasks › Webhooks**. This needs the right
`webhooks.manage`, which the Administrators group of each space has.

![Background tasks › Webhooks, with the secret of a new webhook](../images/admin-webhooks.png)

## Making a webhook

1. Click **New webhook**.
2. Type a **Name** that tells you what the webhook is for. If you leave it empty, SFE uses the address's host name.
3. Type the **Address** of the receiver. It must start with `https://`. It can start with `http://` only when the
   server's administrators let the server call its own network (see
   [Where SFE may send messages](#where-sfe-may-send-messages)).
4. Choose the **Events** that the receiver should hear about.
5. Leave **Send messages** ticked, and click **Save**.

![The sheet of a new webhook](../images/webhook-editor.png)

SFE then shows the webhook's **secret**, which starts with `whsec_`. Copy it and give it to the receiver, so that the
receiver can check that the messages come from your server. **SFE shows the secret only this once.** If you lose it,
click **Make a new secret** on the webhook's line. The old secret stops working at once.

Each webhook in the list has these buttons:

- **Send test** sends a test message (event `webhook.test`) to the address, even when the webhook is turned off.
- **Last messages** shows the last messages of the webhook, with whether they arrived, the receiver's answer and how
  long it took. SFE keeps the last 50 messages of each webhook.
- **Change** changes the name, the address, the events, or whether the webhook sends messages.
- **Make a new secret** replaces the secret, after asking.
- **Delete** removes the webhook and its messages, after asking.

A space can have 20 webhooks at most.

## Events

| Event | When SFE sends it | What `data` holds |
|---|---|---|
| `files.added` | Files entered the space: they were uploaded, copied, extracted or restored, or a scan found them | `count`, and `paths`: the paths of the first 10 files at most |
| `scan.ended` | A scan of the space ended, whether it finished, was cancelled or failed | `runId`, `task`, `outcome`, `path`, `started`, `finished`, `summary` |
| `sync.ended` | The index of a connection's files was brought up to date | the same fields; `path` is the connection's name |
| `task.failed` | A background task of the space failed (a scan, a sync, reading photo details…) | the same fields |

Files that arrive together make **one** message, never one message per file. SFE waits until no new file has arrived
for 30 seconds, or until the first file has waited for 5 minutes, and then sends one message with the count. A scan
tells all the files that it found in one message when it ends.

A failed scan sends both `scan.ended` and `task.failed`, if the webhook has both events.

### What a message tells

A message never tells more than the account that made the webhook can see in the space:

- `paths`, and the `path` of a scan, list only the files and folders that this account may browse. The count is
  always there.
- `summary`, and the name of a connection, are there only when this account may see the background tasks
  (`tasks.view`).
- If the account that made the webhook is deleted, the webhook keeps working, but its messages hold no paths.

## The message

SFE sends each message as an HTTP `POST` with a JSON body, following the
[Standard Webhooks](https://www.standardwebhooks.com/) specification:

```http
POST /api/webhook/sfe-files HTTP/1.1
Content-Type: application/json; charset=utf-8
User-Agent: SFE-Webhooks
webhook-id: msg_6f1d2c3b4a5968778695a4b3c2
webhook-timestamp: 1796637600
webhook-signature: v1,K5oZfzN95Z9UVu1EsfQmfVNQhnkZ2pj9o9NDN/H/pI4=

{"type":"files.added","timestamp":"2026-12-07T10:00:00+00:00","space":"home","data":{"count":12,"paths":["Photos/2026/IMG_0001.jpg","Photos/2026/IMG_0002.jpg"]}}
```

- `type` is the event, `timestamp` is when it happened, and `space` is the short name of the space.
- `webhook-id` is the same on every attempt of one message. A receiver that gets the same id twice can drop the
  second one.
- The receiver should answer with a status from 200 to 299, quickly. SFE doesn't read the answer's body.

### Checking the signature

`webhook-signature` is `v1,` followed by an HMAC-SHA256, in base64. Its key is the secret without its `whsec_` prefix,
decoded from base64. The signed text is the message's id, its timestamp and its body, joined with dots:
`{webhook-id}.{webhook-timestamp}.{body}`. To check a message, the receiver computes the same value and compares it.
It should also refuse a message whose timestamp is more than 5 minutes away from its own clock, so that nobody can
send an old message again.

The libraries of the Standard Webhooks project check all of this for you. Without them, this is the check in Python:

```python
import base64, hashlib, hmac, time

def is_from_sfe(secret, headers, body):
    """True when the message was signed with the webhook's secret in the last 5 minutes."""
    key = base64.b64decode(secret.removeprefix("whsec_"))
    signed = f"{headers['webhook-id']}.{headers['webhook-timestamp']}.".encode() + body
    expected = "v1," + base64.b64encode(hmac.new(key, signed, hashlib.sha256).digest()).decode()
    recent = abs(time.time() - int(headers["webhook-timestamp"])) < 300
    return recent and any(hmac.compare_digest(expected, s) for s in headers["webhook-signature"].split())
```

`body` must be the bytes as they arrived, before any JSON parsing.

## When a message doesn't arrive

- If the receiver can't be reached, doesn't answer within 15 seconds, or answers with a status of 500 or more (or
  408 or 429), SFE tries again after 30 seconds, 2 minutes, 10 minutes, 1 hour and 4 hours. After 6 attempts, SFE
  gives the message up.
- If the receiver answers with another status of 400 to 499, SFE doesn't send the message again.
- SFE never follows a redirect (a status from 300 to 399). Type the address that the redirect leads to instead.
- If 15 attempts in a row fail, SFE turns the webhook off and writes a warning in the [log](logs.md). The webhook then
  shows **Turned off after failures**. If the receiver answers 410 (Gone), SFE turns the webhook off at once. Once the
  receiver works again, click **Change**, tick **Send messages** and save.
- Messages wait in the accounts database, so a restart of SFE doesn't lose them. A webhook keeps 100 messages waiting
  at most: while it has that many, SFE drops new ones and writes a warning in the log.

## Where SFE may send messages

SFE sends messages under the same rules as the [connections](connections.md) whose address people type:

- **By default, SFE doesn't call the server's own computer or its network** (addresses such as `127.0.0.1`,
  `192.168.x.x` or `10.x.x.x`). SFE checks the address that the name leads to each time it connects, so a name that
  points to the network later is refused too.
- To send messages to a receiver on your own network, such as Home Assistant at home, the server's administrators set
  `Sfe:Connections:AllowPrivateAddresses` to `true` in the [configuration](../configuration.md). Addresses may then
  also start with `http://`, because receivers on a home network often have no certificate. Only do this when the
  people who can make webhooks may reach your network.
- When `Sfe:Connections:AllowedHosts` lists host names, webhooks can only call those hosts.

## Examples of receivers

These examples show the receiving side. They were written from the receivers' own documentation and **haven't been
checked against a real install yet**: if a step differs in your version, follow the receiver's documentation.

### Home Assistant

Home Assistant receives webhooks with an automation whose trigger is **Webhook**. Home Assistant doesn't check the
signature, so keep the webhook id long and hard to guess: it works as a password. Unchecked:

```yaml
alias: Photos arrived
triggers:
  - trigger: webhook
    webhook_id: sfe-files-3b9f1c7a2d
    allowed_methods: [POST]
    local_only: true
actions:
  - action: notify.notify
    data:
      message: "{{ trigger.json.data.count }} new files in SFE"
```

The address of the webhook in SFE is then `http://<Home Assistant's address>:8123/api/webhook/sfe-files-3b9f1c7a2d`.
With `local_only: true`, Home Assistant accepts it only from your own network, so the server's administrators must
allow private addresses ([above](#where-sfe-may-send-messages)).

### ntfy

ntfy sends the body of a message to the phones that follow a topic. With its message templates, the notice can show
the count instead of the whole JSON. Unchecked:

- Address: `https://ntfy.example.com/sfe-files?tpl=yes&t=SFE&m={{.data.count}}%20new%20files`, where `sfe-files` is
  your topic. Without `tpl`, the phones show the JSON as it is.
- Choose only the events that the template fits, or make one webhook per event, each with its own `m=` text.
- A topic on a public ntfy server can be read by anyone who knows its name: choose a name that is hard to guess, or
  use your own ntfy server with access control.

### Gotify

Gotify takes messages at `/message?token=<application token>`, but it needs a body with a `message` field, which SFE's
messages don't have. Put n8n or Home Assistant between them: they receive SFE's message and send Gotify the text that
you choose. Unchecked.

### n8n

1. Add a **Webhook** node, with **HTTP Method** `POST` and a path, for example `sfe`. Set **Respond** to
   **Immediately**. Use the node's **Production URL** as the webhook's address in SFE. Unchecked.
2. To check the signature, add a **Code** node after it that computes the HMAC as in
   [Checking the signature](#checking-the-signature) (Node's `crypto.createHmac('sha256', key)`), from the node's raw
   body. In n8n, the raw body needs the Webhook node's option **Raw Body**. Unchecked.
3. Then branch on `{{ $json.body.type }}` (`files.added`, `scan.ended`, `sync.ended`, `task.failed`) and act on
   `{{ $json.body.data }}`.
