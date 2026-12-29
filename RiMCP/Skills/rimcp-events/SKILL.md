---
name: rimcp-events
description: Read RimMCP's event feed (the watch-events JSONL file) while playing RimWorld through RimMCP. Use it when you want to be told of letters, alerts, messages and fired watches instead of polling, when you set up a watcher on the events file, or when you catch up on what happened during long work.
---

# Reading RimMCP's event feed

RimMCP writes what the game tells the player, and every watch that fires, as one JSON object per line in an events file. Follow it so you learn of events; catch up with `list_watch_events` so you never act on a line late.

What a line means for play (each `letterDef`, `alert`, `messageType`, mental state or incident) is in the agent reference: [its index](../../Docs/agent-reference/README.md), whose path `get_game_context` gives as `agentReference`. Open only the file the index points you to.

## Files

`list_watches` gives the paths: `eventsFile` (the feed) and `statusFile`. Never hard-code them; they sit under the game's save-data folder, which differs by platform. `list_watches` also gives `session` and `cursor` for `list_watch_events`, and `feed`: whether the feed runs now and the rule.

`statusFile` is one JSON object, rewritten every 10 seconds while the feed runs: `state`, `loadId`, `tick`, `paused`, `watches`, `lastSeq`, `utc`. When its `utc` is more than about 30 seconds old, the game is closed, frozen in the background (RimWorld's Run in background is off), or the feed is paused (then it has a `feed` note).

The events file rotates at 1 MB to `watch-events.1.jsonl`. `tail -F` follows the rotation.

## The gate: keep the feed running

The feed writes notification lines only while a watch is set or an agent request came in the last 10 minutes. With neither, it writes `feedPaused` and stops; the next request writes `feedStarted`. Nothing that happened between those two lines was written. Read `get_events` for that gap.

Every load, including a reload of the same save, drops all watches (a `watchesDropped` line lists them). So after every `gameLoaded` line:

1. Set at least one standing watch with `mode` repeat. It keeps the feed running while you work without calls.
2. Read `list_watches` again for the new `cursor`.

## Lines

Every line has `seq` (rising, per run), `session` (one per game run), `type` and `utc` (when it was written). Game lines add `tick` and `loadId`.

- `letter`: `letterId`, `letterDef`, `label`, `text`, `tick` (when it arrived), `targets`, `quest`, `faction`. `expiresAtTick` marks a letter that leaves the stack unanswered at that tick (joiners, visitors, quest offers); it is written whatever `minSeverity` says. `waiting` is true when the letter was still in the letter stack as the line was written. Check `get_events` to see whether it still is.
- `message`: an on-screen message. `messageId`, `text`, `messageType`, `targets`. `repeat` and `count` mark one the game showed again; `history` says whether the History tab keeps it.
- `alert`: `event` is one of these:
  - `appeared`: written after the alert has shown for the hold time. Critical alerts are written at once. `atLoad` marks one already showing when the game loaded or the feed restarted, and `bounced` marks one that rang the bell.
  - `cleared`: the alert is gone; this line ends it.
  - `changed`: its label, priority or culprits changed (`changed`, `culpritsAdded`, `culpritsRemoved`).
  - `flapping`: it came back soon after clearing. It is written once, then `steady` or `cleared` once it settles.
  - `escalated`, `deescalated`, `moved`: its culprits passed to another alert in one moment (minor to major break risk, say), with `from`.

  Alert lines carry `alert`, `label`, `priority`, `explanation`, `culprits` and `culpritCount`.
- `fired`: a watch fired. `watchId`, `label`, `condition`, `now`, `previous`, `heldHours`, `time`, `context`. `spent` true means a once watch is used up. A repeat watch gives `armed` and `canFireAgainFromTick`, and `canFireAgainNote` says when.
- Lifecycle lines:
  - `started`: RimMCP started.
  - `gameLoaded`: has `loadId` and `tick`.
  - `toMainMenu`, `watchesDropped`: list the `dropped` watches.
  - `quitting`.
  - `feedPaused`, `feedStarted`.
  - `linesDropped`: lines lost while the file could not be written, with `count`.

Letter, message and alert lines have `severity`: `low`, `medium`, `high` or `critical`. RimMCP maps it from the letter def's pause mode, the message type or the alert priority; it is not the incident's category.

## Following the file

Every stage of the pipe must be line-buffered. A filter that is not line-buffered holds lines and delivers them late, in blocks: use `grep --line-buffered`, `jq --unbuffered`, or `stdbuf -oL` before any other tool.

The default filter below keeps fired watches, letters, lifecycle lines and anything high or critical. It drops alerts that were already showing at load, and alert churn (`changed`, `steady`, `moved`).

POSIX shell:

```sh
tail -n 0 -F "$EVENTS" \
  | grep --line-buffered -E '"type":"(fired|letter|started|gameLoaded|toMainMenu|quitting|watchesDropped|feedPaused|feedStarted|linesDropped)"|"severity":"(high|critical)"' \
  | grep --line-buffered -v '"atLoad":true' \
  | grep --line-buffered -vE '"event":"(changed|steady|moved)"'
```

PowerShell (it streams line by line, but `-Wait` does not follow the rotation; restart it when the file rotates):

```powershell
Get-Content -LiteralPath $Events -Wait -Tail 0 | ForEach-Object {
  $l = $_ | ConvertFrom-Json
  $keep = $l.type -in 'fired','letter','started','gameLoaded','toMainMenu','quitting','watchesDropped','feedPaused','feedStarted','linesDropped' -or $l.severity -in 'high','critical'
  if ($keep -and -not $l.atLoad -and $l.event -notin 'changed','steady','moved') { $_ }
}
```

Fewer alerts belong in `set_notifications` (`alertHoldMinutes`, `alertGapMinutes`, `minSeverity`), not in a tighter grep. The hold and gap filters know when an alert truly cleared; a grep does not.

## Delivery lag: catch up yourself

A background watcher run by your agent harness hands you its lines only between your turns. During a long turn, lines wait. So call `list_watch_events` with `since` (your last `cursor`) and `session`:

- at the start and at the end of any long piece of work;
- before you give the player a status summary;
- after any `gameLoaded`.

Keep the `cursor` it returns. `reset` true means lines were missed: your cursor is from another run, or older than the last 500 lines kept. Read `get_events` then. `more` true means call again.

Before acting on a line, check that it is still current:

- Compare its `tick` with the `tick` of your latest reply (every reply's envelope has one): 2,500 ticks are one game hour.
- Compare its `utc` with the time now.
- Compare its `loadId` and `session` with the current ones. A different value means another game or another run.

An old alert may have cleared since (look for its `cleared` line), and an old letter may have been answered. Read the game again before you explain or act.

## Limits

- The player sees an urgent letter before you can react. The game pauses on a letter only when the player's automatic pause setting covers that letter's pause mode.
- Some events send no letter: some only a message, some nothing at all (a revenant, for one). The feed does not reveal what the game does not show; the agent reference's feed-incidents.md lists them.
- Watches are checked every 250 ticks (every 2 seconds while paused), so a `fired` line comes up to that much after the change.
- At most 50 watches.
- In a Multiplayer session, `set_watch`, `cancel_watch` and `set_notifications` are refused; the reads still work.
- If the file cannot be written, up to 5,000 lines are kept and written later; beyond that, a `linesDropped` line counts the loss.

## Example

1. After `load_game` finishes, the feed shows `gameLoaded`. Call `set_watch` with `kind` pawn, `id` the colonist, `field` breakRisk, `op` ne, `value` none, `mode` repeat, and a `label`.
2. Call `list_watches`. Note `eventsFile`, `session` and `cursor`, and start the tail on `eventsFile` in the background.
3. A line arrives between turns: `"type":"letter"`, `"letterDef":"ThreatBig"`, `"severity":"critical"`, `"waiting":true`. Compare its `tick` with your last reply's tick. Read `get_events` for the letter and `list_threats` for the raid, then act.
4. After a long build order, call `list_watch_events` with `since` set to your cursor and `session`. You see a `fired` line for the break-risk watch, one game hour old, and its `alert` lines. Check the pawn with `get_pawn` before telling the player anything.
