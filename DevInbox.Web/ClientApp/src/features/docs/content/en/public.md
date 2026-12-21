# Dev Inbox

Dev Inbox is a personal developer workspace that gathers your **GitHub pull requests**, **Azure DevOps work items and pull requests**, and your **private notes** into one inbox, so you always know what needs your attention.

## What you get

- **One inbox** for everything that involves you: PRs you authored, reviews requested from you, items assigned to you and mentions.
- **Smart views** such as *Needs attention* and *Stale* so nothing slips through.
- **Powerful filtering** by source, type, reason, status, repository or team, plus search and sorting.
- **Private notes**, standalone or attached to a PR or work item, with tags and follow-up dates.
- **Automatic sync** in the background, with in-app alerts and optional browser notifications.
- **Keyboard-first** workflow with a command palette (`Ctrl/⌘ + K`).
- Light and dark theme, and adjustable density.

## How it works

1. Create an account (or sign in with GitHub).
2. Connect GitHub and/or Azure DevOps with a Personal Access Token (PAT).
3. Dev Inbox syncs your items. You triage them: mark done, save, add notes.

Dev Inbox is **read-only** towards GitHub and Azure DevOps. Whatever you do in Dev Inbox (done, saved, notes) stays in Dev Inbox and is never written back.

## Getting started

[Create an account](/register) or [sign in](/login). The full user guide is available inside the application once you are signed in.

## FAQ

### Is Dev Inbox changing anything on GitHub or Azure DevOps?
No. It only reads data. Marking an item as done or adding a note never touches the original item.

### Why do I need a Personal Access Token?
A PAT lets Dev Inbox read your items on your behalf. For GitHub it needs the `repo` and `read:user` scopes. For Azure DevOps, create a PAT scoped to a single organization; you can connect several organizations.

### Is my token safe?
Tokens are encrypted at rest and are never written to logs. You can disconnect an integration at any time.

### What happens when I disconnect an integration?
All items imported from that integration are removed from your inbox. Your account stays.

### What happens when my token expires?
The integration is marked as *Token expired*. Create a new PAT and reconnect; nothing else is lost.

### Can I use it without connecting anything?
Yes, you can create notes, but the inbox is most useful with at least one integration connected.

### How often does it sync?
On sign-in, whenever you press *Sync*, and in the background every 5 to 60 minutes (default 15, configurable in Settings).

### How do I get notified?
New and updated items appear as in-app alerts. You can also enable browser notifications in Settings; they are shown when no Dev Inbox tab is focused.

### How do I delete my data?
In *Settings → Danger zone* you can delete your account. All your data and integrations are removed.

### Which integrations are supported?
GitHub and Azure DevOps.
