# Fork notes

[Back to PhoneBox](../README.md) · [Privacy](../PRIVACY.md) · [Changelog](../CHANGELOG.md)

This fork follows [ersinkoc/phonebox](https://github.com/ersinkoc/phonebox) and keeps one difference: AI quota accounts
read from the installed `ai-usagebar` CLI. Everything else, the browser panel for an iPhone included, is upstream's.

| | |
|---|---|
| Fork version | [`version.md`](../version.md) (its changelog entries are marked **Fork**) |
| Upstream point | `1d4a1d3362cd883c71d9555fdd4c44ed6095a865`, 2026-12-23: 0.13.0 and the changes after it |
| Upstream version | `<Version>` in `agent/PhoneBox.Agent/PhoneBox.Agent.csproj`, also what the app shows; never edited here |

There is no packaged release of this fork: build it from source ([Development](DEVELOPMENT.md#build-and-run)). Turn off
**Settings › General › Updates › Install new releases automatically**: updates come from upstream's releases, so the next
one would replace this build and drop the ai-usagebar option.

## Read accounts from ai-usagebar

Turn on **Settings › General › AI quotas & CodexBar › Read accounts from ai-usagebar** (`codexBar.aiUsageBar`). The CLI
must be installed on the computer; set its full path (`codexBar.aiUsageBarPath`) when it is neither on `PATH` nor at
`~/.cargo/bin/ai-usagebar`. The path is never sent to the phone.

- While it is on, every quota card comes from `ai-usagebar usage --json`. CodexBar and PhoneBox's own quota readers do not
  run, and nothing falls back to them: when the CLI fails, the cards say so, with the last good reading if there is one.
- The CLI runs about once a minute, and at once on `/api/refresh`, only while an enabled page shows quotas (a Quotas,
  CodexBar or Quota ring widget, or a Clock with its status line) or an enabled rule watches a quota. It answers from its
  own cache first, but may refresh its providers with its own sign-ins, so this is not an offline-only source.
- Accounts keep the ids of the report, for example `claude@me`, `claude@work`, `codex` and `supergrok` (`anthropic` and
  `anthropic-desktop` become `claude`, `openai` becomes `codex`). A widget with a provider list of its own offers them as
  checkboxes. `claude` stands for every Claude account; `claude@work` for that one. An id the report does not have gets a
  "Configure … in ai-usagebar" card, not a zero reading.
- The shared list (**Tracked AI services**) also keeps such ids while the option is on. It has no checkbox for them, so
  they are added there in `config.json`; picking the accounts in the widget needs no file.
- Rows that sit beneath an overall meter are not drawn as rings of their own: SuperGrok's per-product slices of its weekly
  limit (report group `Breakdown`) and Claude's recent sessions (group `Sessions`).

PhoneBox starts the CLI without a shell, with fixed arguments, a 25-second limit and a cap on its output. It never reads
the CLI's credentials, and replaces its error texts with fixed ones, because they can hold account details.

## Coming from the old Safari / PWA panel

Up to 0.10.1 this fork had a browser panel of its own (**General › Safari / PWA**, port 8767, `/kiosk/`). Upstream has
since built one, and 0.11.0 uses it. Its guide is [Browser panel](GUIDE.md#browser-panel-any-phone-tablet-or-computer).

1. On the computer, in **Settings › General › Wi-Fi & Tailscale**, turn on the Wi-Fi connection and **Browser panel**,
   save, and restart when asked.
2. Click **Add a browser**, open the address it shows (`https://<computer>:8766/panel/`) on the iPhone and enter the code.
   Pairings of the old panel do not carry over.
3. On the iPhone, delete the old Home Screen icon and remove the old certificate profile (**Settings › General › VPN &
   Device Management**). Nothing uses it any more, and the iPhone would go on trusting that certificate authority.
4. On the computer, delete `kiosk-ca.pfx`, `kiosk-server.pfx` and `kiosk-devices.json` from PhoneBox's settings folder
   (macOS: `~/Library/Application Support/PhoneBox`). They hold the old panel's private keys and pairings.

What is different:

- **Certificate.** Upstream's panel has no profile to install. At a local address Safari warns about the certificate, and
  iOS may not keep a Home Screen icon of such a page. Through `tailscale serve` there is no warning; the guide has the
  command. Each address is paired on its own.
- **Access.** A paired browser reaches what the phone reaches over Wi-Fi: media, volume, shortcuts, the Control Deck, AI
  sessions and, while the phone app is connected, their permission prompts. The old panel was monitoring-only unless you
  allowed controls, and never answered prompts. Upstream has no monitoring-only pairing. The terminal, the trackpad,
  dictation and the clipboard stay out of reach of a browser. **Revoke** ends a pairing at once.
- **Lifetime.** A pairing lasts until you revoke it, or up to 400 days, instead of 30.

## Syncing with upstream

Merge upstream's `main` (a merge commit, never a squash), take its side everywhere, and keep these:

| Only in this fork | In upstream's files |
|---|---|
| `agent/PhoneBox.Agent/AiUsageBar.cs`: runs the CLI and reads its report | `Config.cs`: the two settings, `ForPhone()` and `AiUsageBarIds()` |
| `agent/PhoneBox.Agent/QuotaMonitor.AiUsageBar.cs`: the source of the cards | `QuotaMonitor.cs`: one line in `Snapshot`, one in `IsCodexLiveEnabled`, two places in `RunUsageLoopAsync` |
| `agent/PhoneBox.Agent.Tests/AiUsageBarTests.cs` | `ConfigTests.cs`: the path is a setting the phone does not get |
| `tools/ui-tests/ai-usagebar-settings.spec.js` | `settings.html`: the option, and `bindCodexBar` keeping ids without a checkbox |
| `android/app/src/main/assets/www/locale-zz-ai-usagebar.js`: the option in 25 languages | `www/index.html` and `settings.html`: the script tag of that file |
| `docs/FORK-NOTES.md`, `version.md` | `README.md`, `PRIVACY.md` and `CHANGELOG.md`: one paragraph, one row, the **Fork** entries |

Then set the upstream point above, raise `version.md`, and check that `git diff <upstream point>` lists only these files.
A provider reader upstream adds later must stay off while the option is on: it belongs below the ai-usagebar check in
`RunUsageLoopAsync`, or needs a check of its own when it runs outside that loop.

Upstream has the same idea on its [roadmap](ROADMAP.md) ([ersinkoc/phonebox#371](https://github.com/ersinkoc/phonebox/issues/371)).
When it ships there, compare the two and drop this one if upstream's covers named accounts.

Settings, account choices, certificates and paired devices are per-install data. No personal configuration, keys,
certificate private keys or account cache is included in this repository.
