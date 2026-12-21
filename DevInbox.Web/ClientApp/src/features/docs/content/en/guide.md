# Dev Inbox User Guide

## Concepts

- **Inbox item** – a GitHub PR, an Azure DevOps (ADO) work item or PR, or a note. Notes are inbox items too, so they share filters, search and states with everything else.
- **Reason** – why an item is in your inbox (see [Reasons](#reasons)).
- **State** – *To Do*, *Done*, *Saved* or *Closed*.
- **Read-only** – Dev Inbox never writes back to GitHub or Azure DevOps. Done, saved and notes live only in Dev Inbox.

## Quick start

1. Register or sign in (email and password, or *Sign in with GitHub*).
2. On the onboarding page connect GitHub and/or Azure DevOps (see the [Integration Guide](#integration-guide)).
3. A first sync starts automatically; a loading bar in the header shows progress.
4. Open the inbox and start triaging.

## Integration Guide

### Connecting GitHub

1. In GitHub create a Personal Access Token (classic or fine-grained) with the `repo` and `read:user` scopes.
2. In Dev Inbox open *Settings → Integrations* (or the onboarding page), paste the token into the GitHub card.
3. Optionally fill *Expires on* so Dev Inbox can warn you before the token expires.
4. Connect. A sync starts and your pull requests appear.

Imported: pull requests you authored, were asked to review (or already reviewed), are assigned to, or are mentioned in.

### Connecting Azure DevOps

Azure DevOps tokens are scoped to **one organization**, so you connect each organization separately.

1. In Azure DevOps create a PAT for the organization with read access to work items and code.
2. In *Settings → Integrations* open the Azure DevOps card and enter the **organization name** (for `https://dev.azure.com/contoso` it is `contoso`) and the token. *Expires on* is optional.
3. Connect. Repeat for additional organizations.

Imported: work items assigned to you or created by you, and pull requests you created or review, across the organization's projects. The first sync looks back 180 days.

### Token status and reconnecting

Each card shows its status. If it says **Token expired** (or invalid), create a new PAT and connect again. The card also shows details of the last sync.

### Disconnecting

Disconnecting GitHub removes all GitHub items from your inbox. Disconnecting an ADO organization removes only that organization's items. This only affects Dev Inbox, never GitHub or Azure DevOps.

## The inbox

The screen has three areas: the **sidebar** (navigation and views), the **list**, and the **detail panel**. On mobile there is a bottom navigation bar and the sidebar opens as a drawer.

### Reasons

| Reason | Meaning |
|---|---|
| Authored by me | You created it |
| Review requested | Your review was requested or you reviewed it |
| Assigned to me | You are the assignee (wins over *Authored* for ADO work items) |
| Mentioned | You were @-mentioned |
| Follow up | An item with a follow-up date |
| Note | A standalone note |

### States

- **To Do** – anything not marked done.
- **Done** – marked by you; reversible.
- **Saved** – bookmarked by you.
- **Closed** – the PR was merged/closed, or the work item was completed/removed. Closed items are hidden from all views except **Closed**.

### Views

| View | What it shows |
|---|---|
| Inbox | Everything open |
| Review requests, Mentions, Assigned, My PRs | Items filtered by reason |
| GitHub items / ADO items | Items by source |
| Notes | Your notes |
| Saved | Items you saved |
| To Do | Items not marked done |
| **Needs attention** | Open items that need you: review requested, follow-up date reached, or an assigned/mentioned item you have not seen since it changed |
| **Stale** | Open items not done or saved, with no activity for 14 days (and not in Needs attention) |
| Done | Items you marked done |
| Closed | Merged/closed/completed items |

The **Repositories** and **Teams** groups in the sidebar list your GitHub repositories and ADO teams; click one to show only its items.

### Filtering, searching and sorting

- Filters can be combined (source, type, reason, status, repository/team). Active filters show as chips you can dismiss individually.
- The filter is stored in the URL, so you can bookmark or share a filtered view.
- **Search** matches titles and external ids (e.g. a PR number). Enter at least 2 characters. Press `/` to focus the search bar.
- **Sort**: Newest activity (default), Oldest activity, Recently created, Most discussed.
- The list loads more items as you scroll.

### Bulk actions

Long-press an item to start selecting. Tick more items, then use the *Actions* menu to mark done/not done or save/unsave. *Cancel* (or deselecting the last item) leaves selection mode.

## Working with an item

Click an item to open its detail panel. The header offers:

- **Mark as done** / not done
- **Save** / unsave
- **Open item** – opens it on GitHub or Azure DevOps in a new tab
- **Add note** – attach a note to this item
- **Close** the panel

The body has collapsible sections. GitHub PRs show description, reviewers (with their review state) and the latest comments and review threads. ADO work items show description, acceptance criteria, reproduction steps (for bugs), related items and comments. A note attached to the item is displayed in its panel. Clicking the item id navigates to that item.

If something changes upstream after you last viewed an item, it is flagged as updated.

## Notes

Notes are private to you and appear in the inbox like any other item.

- **Standalone note** – use the **+ Note** button or press `N`.
- **Attached note** – open an item and use *Add note* or press `Shift + N`. An item can have one attached note at a time.
- Fields: **Title** (required, up to 200 characters), **Body**, **Tags** (type and press Enter) and **Follow up** date.
- When a follow-up date is reached, the note shows up in *Needs attention*.
- A note attached to an item is closed automatically when that item is closed.
- Edit or delete a note from its detail panel.

## Sync and notifications

Dev Inbox syncs:

| When | How |
|---|---|
| After sign-in | Automatically |
| On demand | *Sync* button in the header or `Ctrl/⌘ + R` |
| In the background | Every 5–60 minutes (default 15), also while the tab is unfocused |

The header shows the sync status and last sync time. After each sync you get alerts such as **New: Title (GitHub)** or **Updated: Title (Azure DevOps)**. Up to four are listed, followed by *+N more*. Click an alert to open the item.

**Browser notifications** can be enabled in *Settings → Sync*. They are shown only when you allowed notifications in your browser and no Dev Inbox tab is focused.

## Keyboard shortcuts

`Mod` is `Ctrl` on Windows/Linux and `⌘` on macOS. Shortcuts are ignored while a text field is focused. Open the **command palette** with `Mod + K` (or by tapping `Shift` twice) to search and run any action.

### Essentials

| Keys | Action |
|---|---|
| `Mod + K` or `Shift` `Shift` | Command palette |
| `/` or `Mod + F` | Focus search |
| `J` / `K` | Previous / next item |
| `D` | Mark done / not done |
| `S` | Save / unsave |
| `O` | Open item on GitHub / Azure DevOps |
| `Esc` | Close the dialog or detail panel |

### Notes, sync and layout

| Keys | Action |
|---|---|
| `N` | New note |
| `Shift + N` | Attach note to the open item |
| `Mod + R` | Manual sync |
| `Mod + ,` | Open settings |
| `Mod + \` | Toggle sidebar |

### Go to (press `G`, then a letter within one second)

| Keys | Destination |
|---|---|
| `G` `I` | Inbox |
| `G` `R` | Review requests |
| `G` `M` | Mentions |
| `G` `P` | My PRs |
| `G` `A` | ADO items |
| `G` `H` | GitHub items |
| `G` `N` | Notes |
| `G` `S` | Saved |
| `G` `D` | Done |

## Settings

Open with `Mod + ,` or the profile menu.

- **Appearance** – theme (light/dark), density (relaxed, tight, super-tight) and font size.
- **Sync** – background interval (5–60 minutes) and browser notifications.
- **Integrations** – connect, reconnect or disconnect GitHub and ADO organizations.
- **Danger zone** – delete your account.

## Account and privacy

- Dev Inbox only reads from GitHub and Azure DevOps.
- Tokens are encrypted at rest and never logged.
- **Deleting your account** removes all your data and integrations. This cannot be undone.

## Troubleshooting

**My inbox is empty.** Check that an integration is connected and not expired, that the ADO organization name is correct, and that the PAT has the required scopes. Then press *Sync*.

**An item disappeared.** It may be closed (see the *Closed* view), no longer exist upstream, or belong to a disconnected integration.

**Why is an item in Needs attention?** A review was requested from you, its follow-up date has passed, or an assigned/mentioned item changed since you last looked.

**Stale is empty.** Saved items and items needing attention are excluded from Stale.

**No browser notifications.** Enable them in Settings, allow notifications in your browser, and note they are not shown while a Dev Inbox tab is focused.

**Token expired.** Create a new PAT and reconnect in *Settings → Integrations*.

## Glossary

- **PAT** – Personal Access Token used to read your data from GitHub or Azure DevOps.
- **ADO** – Azure DevOps.
- **Reason** – why an item is in your inbox.
- **Closed** – merged/closed/completed upstream.
