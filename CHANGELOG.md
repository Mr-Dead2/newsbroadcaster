# Changelog

## 1.1.0

Scheduled posts, smoother menus and many fixes. Replace the plugin file and reload it: the config, data and language files of 1.0.0 are used as they are.

#### Scheduled posts
- **Posts that publish themselves.** Type a time in the editor's new **PUBLISH AT** field: `19:00`, `7pm`, `thu 19:00`, `2d 4h` or `2026-11-12 19:00`. The line below it says which day and time that is, and the main button becomes **SCHEDULE ANNOUNCEMENT**.
- **REPEAT:** every day, every week, every 2 weeks or every month. Each time a new copy goes live with its own likes, reads and votes. **EVERY MONTH** keeps the weekday, so a post on the first Thursday comes back every first Thursday, like Rust's forced wipe.
- A scheduled post is a draft until its time: players don't see it. News Management shows it as `SCHEDULED` with `PUBLISHES IN 2D 4H`.
- **NOTIFY ONLINE PLAYERS** and **POST TO DISCORD** count when the post goes live. Drafts remember both now, too.
- If the server was off at that time, the post goes live when it starts. A repeating one goes live once, not once for every time it missed.
- A countdown moves along with each repeat, and of a pinned repeating post only the newest copy stays pinned.
- **Console:** `news.schedule <index|id> <time> [daily|weekly|2weeks|monthly]` schedules a draft, `news.schedule <index|id> off` stops it.
- **Other plugins:** `publishAt` and `repeat` for `API_CreateNews`, and in the payload of `API_GetNews`.
- **COUNTS DOWN TO** takes the same times, so `thu 19:00` and `7pm` work there as well.

#### What you typed is never lost
- **The ✕ in the editor keeps your post.** It sits next to "CHANGES ARE SAVED AUTOMATICALLY" but threw everything away, like CANCEL. Now it closes the editor, and News Management shows the post as UNSAVED. CANCEL still discards it.
- **Starting another post no longer overwrites an unsaved one.** The first letter typed in a new post replaced the unsaved post for good. Now the unsaved one becomes a draft, and the chat says so.
- **SAVE CHANGES on a post that was deleted meanwhile** (by another admin, auto-delete or the storage limit) keeps your text as a new post instead of dropping it.
- After an edit, CANCEL or the theme picker, News Management opens on the page it was on, not on page 1.

#### Smoother and lighter
- **A click redraws only what it changed.** An option or type in the editor and a switch in the player settings draw themselves: 3 or 4 UI elements instead of 105. The text fields stay as they are meanwhile. Ticking a post in News Management draws that row and the footer (62 elements instead of 319).
- **The panel stays when you click around.** Pages, filters, search, sorting and prev / next in a post swap only the content: about a quarter less data for an archive page, half the elements for the next post.
- **Likes, reads and votes are saved faster.** Only posts that changed are put into text again. With 3000 readers on each of 50 posts a save takes about 3 ms instead of 9 on the test machine.

#### Notifications and polls
- **The toast shows while a menu is open.** It was drawn behind the archive, a post or the editor, where it could not be read or clicked. It now shows at the top of the screen, above the menu.
- **A timed poll can be opened again.** Unticking CLOSE VOTING on a poll whose time had run out closed it again a second later and announced the result a second time, in chat and on Discord. Its timer now starts again.
- A poll that closes is updated at once for players who have it open. They still saw the vote buttons, and a click did nothing.

#### Formatted text (`<color>`, `<b>`, `<i>`, `<size>`)
- Titles, archive rows, News Management, toasts and Discord show formatted posts as clean text. Titles showed their tags in capitals, a long text cut in an archive row could show half a tag, and Discord got every tag as typed.
- A long text with bigger lines can be scrolled to its end.

#### Console and other plugins
- `news.show "Title" "" "Big server update"` posted "Big server" as an Update. An empty `""` for the picture works now, and so do quotes inside the text (`\"like this\"`) and real line breaks from RCON tools. `news.poll` takes an empty text.
- `news.resend` on a draft says that it is a draft instead of "sent to 0 players".
- The hook payload has two more keys: `pollResults` (votes per option, so a plugin can act on the winner in `OnNewsPollClosed`) and `draft`.
- Pinning or deleting a draft fires no hook, as documented.
- `countdownTo` given to `API_CreateNews` in ticks is stored exactly; it could be a few microseconds off.

#### Smaller things
- A draft that another admin published while you had it open: saving it notified everyone a second time. It is now saved as an edit of the live post, and the chat says so.
- The editor, `news.show` and `news.poll` say when `StripLinksFromBody` took a link out of the text.
- Clicking a post that was deleted meanwhile redraws the list. The click did nothing before (archive, prev / next and every button in News Management).
- The type names (INFO, WARNING, ALERT, EVENT, UPDATE) are in the language file.
- A read or like reward is not paid to a dead player, who would lose the items on respawn. It is paid the next time.
- Reloading the plugin leaves nothing behind in the server's memory: a cache of numbers stayed there after every reload.
- "1 VOTE" and "1 POST" instead of "1 VOTES" and "1 POSTS"; the `111/120` counter in the popup stays on one line.

## 1.0.0

1.0.0 is the first release of the new NewsBroadcaster. It does not convert files from the earlier builds (numbered up to 1.2.0): if you ran one of those, remove `oxide/config/NewsBroadcaster.json` before you install it. Their data file, `oxide/data/NewsBroadcaster_Data.json`, is not read: 1.0.0 keeps its data in the folder `oxide/data/NewsBroadcaster/`, so delete the old file or keep it for reference. The language file can stay. The lists below say what is in it and what changed since those builds.

#### A premium look
- **Rounded panels and cards.** Panels, cards, the main button of a screen and the popup picture have soft anti-aliased corners. Small controls (buttons, tags, chips, fields) are flat, which keeps every screen light to send. The corner images are generated by the plugin at startup; no extra plugin or download is needed. Set `RoundedCorners` to `false` for square corners everywhere and about 40% fewer UI elements.
- **Soft shadows and glass highlight.** Panels float on a blurred, dimmed background with a soft shadow and a faint highlight along the top edge.
- **Clean, flat design.** Thin dividers replace the heavy header and footer bars. Only the main action on each screen is a filled button; everything else is soft and subtle. Your theme colours still drive everything.
- **Article-style popup.** Type pill and server name in the header, then the title, a "posted by · date" line, then the text. Long titles shrink to fit instead of being cut off.
- **Smooth animations.** Screens reveal top-to-bottom, archive rows cascade in, toasts fade in and out, likes pop and poll bars fade in. Switching screens no longer flashes the game behind the menu. It all runs on the player's client: no lag, no extra traffic.

#### For players
- **Polls.** Any post can have a 2–4 option poll. Vote with one click, see live result bars, and change your vote.
- **Unread tracking.** `NEW` badges, an unread counter and a **Mark all read** button in the archive, plus one chat reminder about posts missed while offline.
- **Better archive.** Clickable rounded cards with thumbnails, type labels, like counts and poll vote counts.
- **Popup navigation.** Prev/next arrows with a `2 / 7` counter; "back to archive" returns to the same page.
- **Live countdown.** Popups that close by themselves show "CLOSES IN 12S"; liking or voting keeps them open.
- **Smoother likes and votes.** Only the button or poll redraws, so the scroll position is kept.
- **Archive filters and search.** Chips for All, Info, Warning, Alert, Event, Update and Polls, plus a search box.
- **Event countdowns.** Posts can show a live timer such as "EVENT STARTS IN 2 DAYS 04:12:33"; the archive shows it too.
- **Timed polls.** Polls can close on their own ("CLOSES IN 5H 12M") and the result is announced in chat.
- **News settings** (`/news settings`): turn off the notification sound, the pop-ups (a chat line instead) or the post shown when joining.
- **New chat commands:** `/news latest`, `/news read`, `/news settings`, `/news help` and `/news admin`.

#### For admins
- **Better editor.** Content on the left, settings on the right: one-click type chips; **Pin to top**, **Notify online players**, **Post to Discord** and **Add poll** toggles; **Preview** before publishing. Fields no longer lose focus while you type.
- **Drafts.** **SAVE DRAFT** keeps a post unpublished; publish it later from the editor, News Management or `news.publish`.
- **Copy post.** **COPY** starts a new post from an existing one.
- **Posts for one group.** Limit a post to an Oxide group (VIP, staff...); everyone else never sees it.
- **Auto-delete** a post 1–30 days after publishing.
- **Poll timer** (1 hour – 7 days) with results in chat and on Discord when a poll closes.
- **Image link check** in the editor (imgur pages, expiring Discord links, GIF / WEBP, non-picture links) and in `news.show`.
- **Character counters** for the title and the text.
- **Notification position:** six spots plus X / Y offsets.
- **RESEND** re-notifies everyone online about an existing post (button or `news.resend`).
- **News Management dashboard.** Five stat cards (published, drafts, reads, likes, poll votes), tabs with counts (All, Published, Drafts, Pinned, Polls), a search box and a sort order (newest, oldest, most read, most liked). Rows show the picture, type and status badges, when a post deletes itself or its poll closes, and reads / likes / votes as numbers.
- **Editor autosave.** Everything typed in the editor is kept. After a disconnect, a restart or a plugin reload, News Management shows the unsaved post with **CONTINUE EDITING** and **DISCARD**.
- **Post from other plugins.** `API_PostNews` / `API_CreateNews` let an event or wipe plugin publish through NewsBroadcaster (see API methods).
- **Theme picker** with colour swatches and pages for extra themes.
- **Console:** `news.poll`, `news.resend`, and `news.delete` / `news.list` with ids.
- **Discord:** type-coloured embeds with timestamp, avatar, poll options and optional `@here` / `@everyone`; poll results when a poll closes.
- **API:** new `OnNewsPollClosed` hook; payloads add `group`, `expiresAt`, `pollEndsAt` and `countdownTo`. New methods for other plugins: `API_PostNews`, `API_CreateNews`, `API_DeleteNews`, `API_GetNews`, `API_GetNewsList`, `API_GetUnreadCount`, `API_ShowNews`.

#### Light on the server
- **Small screens.** An archive page is about 160 UI elements (about 100 with `RoundedCorners` off), a popup about 60, a toast about 35.
- **Redraw cooldown.** Page, filter, search and sort clicks redraw a screen at most once every 0.4 seconds per player. No click is lost: what was clicked in between is drawn together when the cooldown ends.
- **Batched saves.** Likes, reads, votes and paid rewards are written together, 15 seconds after the first change and on every server save, however many players click.
- **No idle timer.** One timer waits for the next auto-delete or poll closing; when nothing is scheduled, no timer runs.
- **No LINQ, pooled lists.** Lists built for a screen come from the game's pool and go back to it; the pinned-first order is kept instead of being sorted for every draw.
- **One toast for everyone.** A broadcast builds the toast once per language and sends the same data to every player, instead of building it again for each of them.
- **Lean UI data.** Labels and other parts nobody refers to are sent without a name, the rest gets a short one. A screen is about 12% smaller on the wire than with Oxide's default 32-character names.
- **In-place updates in one message.** A like, a vote, a countdown that runs out and the editor's counters replace their part of the screen in a single message.
- **Data in four files.** Posts, what players did with them, player settings and editor autosaves are kept apart in `oxide/data/NewsBroadcaster/`, and only a file that changed is written. A like or a read no longer rewrites the posts, an admin action no longer rewrites every reader, and the "seen" markers after a broadcast are a small file of their own. The lists of who read and liked a post take one line each.
- **Pictures stored once.** With ImageLibrary a picture is stored on the server once and players get it by id. List thumbnails are only drawn from that store: by link, the game downloads a picture again every time a screen is drawn.

#### Fixed since the earlier builds
- Clicking a button rebuilt the whole menu: it blinked and the mouse jumped back to the middle of the screen. Now only the content is swapped, in one step, and the cursor stays put.
- Long titles were cut off at the top of the popup.
- The 6th theme button spilled outside the theme panel.
- The notification sound played at the player's position for everyone nearby; it is now private.
- ServerRewards points failed to pay on current Rust builds (wrapped player id).
- Compiles on the November 2026 Rust update (new `FileStorage` API for the rounded-corner images, `StringView` console arguments).
- `/n` broke normal words such as `w/new`.
- Picking a theme said "Theme 'Facepunch.StringView[] 0 1' not found", and the archive and News Management searches looked for that text instead of what was typed (current Rust passes command arguments as a new type).
- A title, name, poll option or search that ended with a backslash stopped the whole screen from drawing (the game cannot read such a text). A space is added after it.
- Double quotes in a text are sent as typographic quotes, which the game shows as they are.
- The editor's hint about new lines broke its own line in game.
- A countdown with exactly a whole number of days left restarted itself many times a second.
- The outline of small flat boxes (switched-off toggles, check boxes, the search field) was hidden on two sides in game.
- A picture could stick out one pixel past its rounded frame.
- A data or config file that can't be read is never overwritten. The console says what to do, and an admin who opens News Management is told that nothing is being saved.
- Texts longer than 12,000 characters are cut when they are entered: the game cannot draw more in one text.
- An admin's editor was replaced by a forced popup when news was posted.
- Players saw a post again as a popup after respawning even though they had already got it live.
- Pinned posts could be deleted by the `MaxStoredAnnouncements` limit.
- The title outline never rendered.
- UI layout broke on servers whose system language uses a comma as the decimal separator.
- An ImageLibrary placeholder showed while an image was still downloading.
- The data file was rewritten on every like or read; saves are now batched (paid rewards too) and flushed on server save and unload.
- When pinned posts and drafts used up `MaxStoredAnnouncements`, a new post was removed the moment it was published.
- **BACK** in the theme picker rebuilt the whole menu (a blink, and the mouse jumped to the middle).
- `news.show "Title" - Restart in 5` read the `5` as a post type and cut it from the text.
- `news.trigger` counted posts differently from `news.list` when drafts were stored, and said "triggered" even when the player could not see the post. It now takes the same index or id as the other commands and tells you when the player can't see it.
- **Mark all read** also marked group posts the player could not see yet.
- A poll whose timer had run out could still be clicked for up to 30 seconds (the vote was ignored).
- A toast for a post that had been deleted stayed on screen when clicked.
- A language file with a broken `{0}` placeholder could stop a command from working.
- Players who never came back stayed in the data file forever; old "last seen" markers are now cleaned up on load.

#### Config options added since the earlier builds
`UnreadReminderOnConnect`, `RequireViewPermission`, `StripLinksFromBody`, `PopupImageFrame` (`Tall` / `Wide`), `ArchiveThumbnails`, `RoundedCorners`, `Notification.Position` (six positions), `Notification.OffsetX` / `OffsetY`, `Discord.AvatarUrl`, `Discord.PostGroupOnlyPosts`, `Discord.PostPollResults`, `Polls.AllowVoteChange`, `Polls.ShowResultsBeforeVoting`, `Polls.AnnounceResults`. All are added to your config with their defaults on first load.


## Earlier builds

Builds before 1.0.0 were numbered up to 1.2.0. 1.0.0 does not convert their config or data file: remove the config before installing it. Their data file (`NewsBroadcaster_Data.json`) is not read, since 1.0.0 keeps its data in `oxide/data/NewsBroadcaster/`; delete it or keep it for reference. The language file can stay.
