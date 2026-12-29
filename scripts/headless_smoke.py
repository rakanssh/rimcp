"""Smoke test against a headless game started by scripts/headless-smoke.sh.

Checks what the regression harness cannot, on a real map: the bridge answers, the watch log gets
its lifecycle lines, a watch fires into it, notification lines arrive with a severity, placement
reports a cooler's sides, and surgery chances come back. Exits non-zero on the first failure.
"""

import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

URL = os.environ["RIMCP_SMOKE_URL"]
TOKEN = os.environ["RIMCP_SMOKE_TOKEN"]
EVENTS = os.environ["RIMCP_SMOKE_EVENTS"]
failures = []


def call(method, path, body=None, query=None):
    url = URL + path + ("?" + urllib.parse.urlencode(query) if query else "")
    data = None if body is None else json.dumps(body).encode()
    request = urllib.request.Request(url, data=data, method=method)
    request.add_header("Authorization", "Bearer " + TOKEN)
    if data is not None:
        request.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.loads(response.read())
    except urllib.error.HTTPError as error:
        return {"status": error.code, "error": error.read().decode(errors="replace")}


def raw_size(path, query=None):
    url = URL + path + ("?" + urllib.parse.urlencode(query) if query else "")
    request = urllib.request.Request(url, method="GET")
    request.add_header("Authorization", "Bearer " + TOKEN)
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return len(response.read())
    except urllib.error.HTTPError as error:
        return -error.code


def sizes(map_id, colonists):
    """Reply sizes, in bytes, of the list tools stage 3 made compact, at their defaults."""
    pawn = colonists[0]["ids"]["id"] if colonists else "none"
    calls = [("list_entities", "/v1/entities"), ("list_mech_groups", "/v1/mech-groups"), ("list_plans", "/v1/plans"),
             ("list_transporters", "/v1/transporters"), ("list_policies", "/v1/policies"),
             ("list_surgeries", "/v1/pawns/%s/surgeries" % pawn), ("list_gizmos", "/v1/things/%s/gizmos" % pawn),
             ("list_watches", "/v1/watches")]
    for name, path in calls:
        print("INFO size %s %d" % (name, raw_size(path, {"mapId": map_id})))
    # Paging: a page of one names the next.
    for name, path, key in [("list_surgeries", "/v1/pawns/%s/surgeries" % pawn, "available"), ("list_gizmos", "/v1/things/%s/gizmos" % pawn, "gizmos")]:
        whole = call("GET", path, query={"mapId": map_id})
        rows = (whole.get("data") or {}).get(key) or []
        if len(rows) > 1:
            first = call("GET", path, query={"mapId": map_id, "limit": 1})
            check(len(first["data"][key]) == 1 and first.get("nextCursor") == 1, "%s pages: limit=1 gives one row and nextCursor 1" % name, {k: first.get(k) for k in ("truncated", "nextCursor")})
            second = call("GET", path, query={"mapId": map_id, "limit": 1, "cursor": 1})
            check(second["data"][key] and second["data"][key][0] == rows[1], "%s: the cursor gives the next row" % name)
    check(call("GET", "/v1/watches", query={"detail": "verbose"}).get("status") == 400, "an unknown detail is refused")
    watches = call("GET", "/v1/watches").get("data", {})
    check(watches.get("fields") is None and watches.get("feed", {}).get("running"), "list_watches leaves the field catalog out by default and says the feed runs", {k: watches.get(k) for k in ("feed", "fieldsHint")})
    check(bool(call("GET", "/v1/watches", query={"include": "fields"}).get("data", {}).get("fields")), "include=fields lists what each watch kind reads")


def check(ok, what, detail=""):
    print(("PASS " if ok else "FAIL ") + what + ("" if ok or not detail else ": " + str(detail)[:600]))
    if not ok:
        failures.append(what)
    return ok


def lines():
    try:
        with open(EVENTS, encoding="utf-8") as handle:
            return [json.loads(line) for line in handle if line.strip()]
    except FileNotFoundError:
        return []


def wait_for(what, test, seconds):
    end = time.time() + seconds
    while time.time() < end:
        found = test()
        if found:
            return found
        time.sleep(2)
    return None


def main():
    context = wait_for("a map", lambda: (lambda c: c if c.get("data", {}).get("programState") == "Playing" else None)(call("GET", "/v1/game-context")) if bridge_up() else None, 240)
    if not check(context is not None, "the game reaches a map with -quicktest"):
        return
    check(context["data"]["versions"]["mismatch"] is False, "the mod was built against the game running", context["data"]["versions"])
    map_id = context.get("mapId")

    types = [line["type"] for line in lines()]
    check("started" in types and "gameLoaded" in types, "the watch log has its lifecycle lines", types[:5])

    pawns = call("GET", "/v1/pawns", query={"mapId": map_id})
    colonists = [p for p in pawns.get("data", {}).get("pawns", []) if p.get("role") == "colonist"]
    if not check(len(colonists) > 0, "list_pawns gives colonists", pawns):
        return
    pawn = colonists[0]["ids"]["id"]

    watch = call("POST", "/v1/watches", {"mapId": map_id, "kind": "pawn", "id": pawn, "field": "drafted", "op": "eq", "value": "true", "requestId": "smoke-watch"})
    check(watch.get("changed") is True, "set_watch takes a drafted watch", watch)
    drafted = call("PUT", "/v1/pawns/%s/drafted" % pawn, {"mapId": map_id, "drafted": True})
    check(drafted.get("changed") is True, "set_pawn_drafted drafts the pawn", drafted)
    fired = wait_for("fired", lambda: [l for l in lines() if l["type"] == "fired"], 60)
    check(bool(fired), "the watch fires into the events file")
    if fired:
        check(fired[0].get("now") in (True, "true"), "the fired line carries the value now", fired[0])
    events = call("GET", "/v1/watches/events", query={"since": 0})
    check(any(e.get("type") == "fired" for e in events.get("data", {}).get("events", [])), "list_watch_events has the fired line")

    alert = wait_for("alert", lambda: [l for l in lines() if l["type"] == "alert" and l.get("event") == "appeared"], 120)
    if check(bool(alert), "an alert appears in the events file after the hold"):
        first = alert[0]
        check(first.get("severity") in ("medium", "high", "critical") and first.get("label"), "the alert line has a label and severity", first)
        hold = call("GET", "/v1/watches").get("data", {}).get("notifications", {}).get("alertHoldMinutes", 10)
        critical = first.get("priority") == "Critical"
        check(critical or first.get("tick", 0) >= hold * 2500 / 60, "it was written only after the hold", first)

    center = context["data"]["maps"][0]["size"] if context["data"].get("maps") and context["data"]["maps"][0].get("size") else None
    x, z = (center[0] // 2, center[2] // 2) if isinstance(center, list) and len(center) >= 3 else (125, 125)
    placement = call("GET", "/v1/placement", query={"mapId": map_id, "def": "Cooler", "x": x, "z": z, "rotation": "north"})
    text = json.dumps(placement)
    check("temperatureControl" in text, "check_placement reports a cooler's sides", placement)
    temp = placement.get("data", {}).get("temperatureControl") or {}
    cold, hot = temp.get("coldSide") or temp.get("cold"), temp.get("hotSide") or temp.get("hot")
    if cold and hot:
        check(cold["cell"]["z"] == z - 1 and hot["cell"]["z"] == z + 1 and cold["cell"]["x"] == x, "a cooler rotated north cools the cell south of it and vents north", temp)
        check(any("outdoors" in p for p in temp.get("problems", [])), "a cooler with both sides outdoors says it does nothing", temp)
    else:
        print("INFO cooler sides as returned:", json.dumps(temp)[:600])

    for drug in ("Beer", "SmokeleafJoint"):
        preview = call("GET", "/v1/defs/" + drug, query={"pawnId": pawn, "mapId": map_id}).get("data", {}).get("ifTakenBy")
        if check(isinstance(preview, dict) and isinstance(preview.get("wouldBeDowned"), bool), "get_def %s with pawnId previews a dose" % drug, preview):
            check(preview["after"]["consciousness"] <= preview["before"]["consciousness"] and preview.get("hediffs"), "the %s preview adds its high and does not raise consciousness" % drug, preview)
            print("INFO %s: before %s after %s downed %s" % (drug, preview["before"], preview["after"], preview["wouldBeDowned"]))
    again = call("GET", "/v1/pawns/" + pawn, query={"mapId": map_id, "detail": "full"}).get("data", {})
    health = again.get("health", {})
    check(isinstance(health.get("capacities"), list) and len(health["capacities"]) > 5 and "downThresholds" in health, "get_pawn detail=full gives every capacity and the down thresholds", health.keys())
    check(not any(h.get("defName") in ("AlcoholHigh", "SmokeleafHigh") for h in health.get("hediffs", [])), "the preview left no hediff on the pawn", health.get("hediffs"))

    surgeries = call("GET", "/v1/pawns/%s/surgeries" % pawn, query={"mapId": map_id})
    check("data" in surgeries, "list_surgeries answers for a colonist", surgeries)
    full = call("GET", "/v1/pawns/%s/surgeries" % pawn, query={"mapId": map_id, "detail": "full"}).get("data", {})
    rows = [r for o in full.get("available", []) for r in (o.get("surgeons") or [])]
    check(rows and all("mayDo" in r and (r["mayDo"] or r.get("whyNot")) for r in rows), "each surgeon row says whether that colonist may do the operation, and why not", rows[:3])
    nobody = not any(r.get("mayDo") for r in rows)
    check(not any(r.get("whyNot") and any("ideoligion" in w for w in r["whyNot"]) for r in rows), "with no Ideology loaded, no ideoligion refuses", [r.get("whyNot") for r in rows if r.get("whyNot")][:5])
    chances = [o for o in surgeries.get("data", {}).get("available", []) if isinstance(o.get("surgeons"), dict) and o["surgeons"].get("best")]
    if nobody:
        compact = [o for o in surgeries.get("data", {}).get("available", []) if isinstance(o.get("surgeons"), dict)]
        check(compact and all(o["surgeons"].get("nobodyMayDo") for o in compact), "with no colonist allowed to operate, each operation says nobodyMayDo", compact[:2])
    elif check(bool(chances), "available operations name the best surgeon", surgeries):
        best = chances[0]["surgeons"]["best"]
        print("INFO best surgeon for %s: %s" % (chances[0].get("label"), json.dumps(best)[:500]))
        chance = best.get("chance")
        check(isinstance(chance, (int, float)) and 0 < chance <= 0.98, "the surgery chance is a number within the game's clamp", best)

    wild = call("GET", "/v1/pawns", query={"mapId": map_id, "filter": "wildAnimals", "groupBy": "species"}).get("data", {})
    species = wild.get("species") or []
    if check(bool(species), "list_pawns groupBy=species sums up the wild animals", wild):
        first = species[0]
        print("INFO nearest species: %s" % json.dumps(first)[:700])
        check(first.get("count", 0) == sum(g["count"] for g in first.get("groups", [])), "a species' groups add up to its count", first)
        check("manhunterOnHarm" in first and "perAnimal" in first, "a species gives the hunter's numbers", first)
        mark = call("POST", "/v1/animals/designations", {"mapId": map_id, "species": first["defName"], "action": "hunt", "count": 1})
        marked = mark.get("data", {}).get("marked") or []
        check(len(marked) == 1 and marked[0]["id"] == first["groups"][0]["nearestId"], "designate_animals marks the nearest one", mark)
        again = call("GET", "/v1/pawns", query={"mapId": map_id, "filter": "wildAnimals", "groupBy": "species"}).get("data", {}).get("species", [])
        check(any(s_.get("defName") == first["defName"] and s_.get("markedHunt") == 1 for s_ in again), "the summary counts the mark", again[:1])
        clear = call("POST", "/v1/animals/designations", {"mapId": map_id, "species": first["defName"], "action": "none"})
        check(len(clear.get("data", {}).get("cleared") or []) == 1, "action none clears the species' marks", clear)

    prisoner(map_id)
    sizes(map_id, colonists)
    rocketswarm(map_id, colonists)
    gravship(map_id)


def rocketswarm(map_id, colonists):
    """The fixture mod placed a loaded rocketswarm launcher near the colonists."""
    buildings = call("GET", "/v1/buildings", query={"mapId": map_id, "limit": 500}).get("data", {})
    found = [b for b in buildings.get("buildings", []) if "Turret_RocketswarmLauncher" in json.dumps(b)]
    if not check(bool(found), "the fixture's rocketswarm launcher is listed", list(buildings.keys())):
        return
    launcher = found[0].get("id") or found[0].get("ids", {}).get("id")
    pos = found[0].get("position", {})
    building, target_x, target_z = {}, None, None
    for dx, dz in ((18, 0), (-18, 0), (0, 18), (0, -18), (12, 12), (-12, -12), (12, -12), (-12, 12)):
        x, z = pos.get("x", 0) + dx, pos.get("z", 0) + dz
        answer = call("GET", "/v1/buildings/%s" % launcher, query={"mapId": map_id, "aimX": x, "aimZ": z})
        if "data" in answer and answer["data"].get("aim") and "refused" not in answer["data"]["aim"] and answer["data"]["aim"].get("canHitNow"):
            building, target_x, target_z = answer["data"], x, z
            break
    turret = building.get("turret") or {}
    print("INFO launcher: %s aim: %s" % (json.dumps(turret)[:700], json.dumps(building.get("aim"))[:400]))
    check(turret.get("range", 0) > 20 and turret.get("activation", {}).get("ready") is True, "get_building gives the launcher's gun and that it is ready", turret)
    if not check(target_x is not None and 16 < building.get("aim", {}).get("distance", 0) < 19, "get_building judges a shot about 18 cells away", building.get("aim")):
        return
    far_x = target_x + (40 if target_x > pos.get("x", 0) else -40) if target_z == pos.get("z", 0) else target_x
    far_z = target_z if target_z == pos.get("z", 0) else target_z + (40 if target_z > pos.get("z", 0) else -40)
    far = call("GET", "/v1/buildings/%s" % launcher, query={"mapId": map_id, "aimX": far_x, "aimZ": far_z})
    check("refused" in far.get("data", {}).get("aim", {}) or "unexplored" in far.get("error", "") or "off the map" in far.get("error", ""), "a shot beyond range is refused as the turret refuses it (or the cell cannot be targeted at all)", far)
    gizmos = call("GET", "/v1/things/%s/gizmos" % launcher, query={"mapId": map_id}).get("data", {})
    activate = [g for g in gizmos.get("gizmos", []) if g.get("kind") == "target" and not g.get("unsupported")]
    if not check(bool(activate), "the launcher's activate button is a target button", gizmos):
        return
    operator = turret.get("activation", {}).get("operators") or []
    pawn = next((c["ids"]["id"] for c in colonists if c.get("name") in operator), None)
    if not check(pawn is not None, "a colonist can operate the launcher", operator):
        return
    body = {"mapId": map_id, "gizmo": activate[0]["id"], "revision": gizmos.get("revision"), "targetId": pawn, "destinationX": target_x, "destinationZ": target_z, "requestId": "smoke-rocketswarm"}
    used = call("POST", "/v1/things/%s/gizmos" % launcher, body)
    print("INFO use_gizmo: %s" % json.dumps(used)[:900])
    check(used.get("data", {}).get("targeting", {}).get("targeting") == "given", "the second target goes to the launcher's own targeting", used)
    forced = call("GET", "/v1/buildings/%s" % launcher, query={"mapId": map_id}).get("data", {}).get("turret", {})
    check(forced.get("forcedTarget", {}).get("cell", {}).get("x") == target_x or "x" in json.dumps(forced.get("forcedTarget")), "the turret holds the target", forced)
    run = call("POST", "/v1/time/advance", {"hours": 2, "requestId": "smoke-rocketswarm-time"}, query={"waitSeconds": 30})
    after = wait_for("cooldown", lambda: (call("GET", "/v1/buildings/%s" % launcher, query={"mapId": map_id}).get("data", {}).get("turret", {}).get("activation", {}) or {}).get("cooldownHours"), 60)
    check(bool(after), "the operator fired it: the launcher is cooling off", run)


def prisoner(map_id):
    """The fixture mod made a prisoner set to recruit."""
    rows = call("GET", "/v1/pawns", query={"mapId": map_id, "filter": "prisoners", "include": "assignments"}).get("data", {}).get("pawns") or []
    found = [r for r in rows if "recruitment" in json.dumps(r)]
    if not check(bool(found), "a prisoner's assignments give its recruitment", rows[:1]):
        return
    text = json.dumps(found[0])
    start = text.index('"recruitment"')
    print("INFO recruitment: %s" % text[start:start + 900])
    check('"resistance"' in text[start:] and '"wardens"' in text[start:] and "resistanceReducedPerTalk" in text[start:], "it gives resistance and each warden's reduction per talk", text[start:start + 400])


def answer_dialogs(seen):
    """Answer each new game dialog with its first option that is not Cancel; returns their texts."""
    texts = []
    for dialog in call("GET", "/v1/events").get("data", {}).get("dialogs") or []:
        key = dialog.get("interactionId")
        if key in seen:
            continue
        seen.add(key)
        print("INFO dialog: %s" % json.dumps(dialog)[:900])
        options = dialog.get("options") or []
        choice = next((o for o in options if "cancel" not in str(o.get("text", o.get("label", ""))).lower()), None)
        if choice is None:
            continue
        answer = call("POST", "/v1/interactions/%s/answer" % key, {"page": dialog.get("page"), "option": choice.get("id"), "requestId": "smoke-%s" % key})
        print("INFO answered: %s" % json.dumps(answer)[:400])
        texts.append(json.dumps(dialog))
    return texts


def gravship(map_id):
    """With Odyssey, the fixture mod placed the starting gravship: preview, launch, land."""
    status = call("GET", "/v1/gravship", query={"mapId": map_id, "suggest": "true"})
    ships = status.get("data", {}).get("gravships") or []
    if not ships:
        print("INFO no gravship on the map (Odyssey not loaded); gravship cases skipped")
        return
    ship = ships[0]
    print("INFO gravship: %s" % json.dumps(ship)[:900])
    print("INFO destinations: %s" % json.dumps(status["data"].get("suggestedDestinations"))[:700])
    if not check(ship.get("canLaunch") is True, "the fixture's gravship can launch", ship):
        return
    destinations = status["data"].get("suggestedDestinations") or []
    if not check(bool(destinations), "get_gravship suggests destinations the tile picker accepts", status["data"]):
        return
    tile = destinations[0]["tile"]
    pilot = next((c["id"] for c in ship.get("crew") or [] if c.get("canPilot")), None)
    if not check(pilot is not None, "a colonist can pilot", ship.get("crew")):
        return
    body = {"mapId": map_id, "tile": tile, "pilotId": pilot}
    preview = call("POST", "/v1/gravship/launch", body)
    pd = preview.get("data", {})
    print("INFO preview: outcome %s reasons %s participants %s notInRitual %s cannotJoin %s" % (pd.get("outcome"), pd.get("reasons"), pd.get("ritualParticipants"), pd.get("colonistsNotInRitual"), pd.get("cannotJoin")))
    check(bool(pd.get("ritualParticipants")), "the preview names who takes part in the launch ritual", pd)
    check(not pd.get("colonistsNotInRitual") or pd.get("cannotJoin"), "every colonist who can boards by default", pd)
    check(preview.get("data", {}).get("outcome") == "wouldLaunch" and preview.get("changed") is False, "launch_gravship without confirm only previews", preview)
    after = call("GET", "/v1/gravship", query={"mapId": map_id}).get("data", {})
    check(not after.get("flight") and not after.get("pendingLaunch"), "the preview changed nothing", after.get("flight"))
    refused = call("POST", "/v1/gravship/launch", dict(body, tile="0,0" if tile != "0,0" else "1,0", confirm=True, requestId="smoke-grav-bad"))
    check(refused.get("data", {}).get("outcome") == "refused" or refused.get("status") in (400, 404, 409), "a destination the picker refuses is refused before anything runs", refused)
    go = call("POST", "/v1/gravship/launch", dict(body, confirm=True, requestId="smoke-grav"))
    print("INFO launch: %s" % json.dumps(go)[:700])
    if not check(go.get("data", {}).get("outcome") == "ritualStarted", "launch_gravship confirm starts the launch ritual", go):
        return
    seen, asked, phase = set(), [], None
    for step in range(24):
        call("POST", "/v1/time/advance", {"hours": 1, "stopOn": ["death"], "requestId": "smoke-grav-time-%d" % step}, query={"waitSeconds": 20})
        asked += answer_dialogs(seen)
        flight = call("GET", "/v1/gravship", query={"mapId": map_id}).get("data", {})
        phase = (flight.get("flight") or {}).get("phase")
        print("INFO step %d phase %s pending %s" % (step, phase, json.dumps(flight.get("pendingLaunch"))[:200]))
        if phase in ("travelling", "placingLanding", "cutscene"):
            break
    check(any("ConfirmGravEngineLaunch" in a or "launch" in a.lower() for a in asked) or phase is not None, "the game's launch confirmation came to answer_dialog", asked)
    check(phase in ("travelling", "placingLanding", "cutscene"), "the gravship took off for its destination", phase)
    for step in range(24):
        if phase == "placingLanding":
            break
        if phase == "cutscene" and step >= 3:
            # The takeoff cutscene waits for the game to render the ship (GravshipCapturer), which a
            # headless game never does: travel and landing need a game with a screen.
            print("INFO the takeoff cutscene does not finish headless; travel and landing are not tested here")
            return
        call("POST", "/v1/time/advance", {"hours": 1, "stopOn": ["death"], "requestId": "smoke-grav-fly-%d" % step}, query={"waitSeconds": 20})
        answer_dialogs(seen)
        phase = ((call("GET", "/v1/gravship").get("data", {}).get("flight")) or {}).get("phase")
    if not check(phase == "placingLanding", "the gravship arrived and waits for its landing", phase):
        return
    landing = call("GET", "/v1/gravship").get("data", {}).get("flight", {}).get("landing") or {}
    print("INFO landing: %s" % json.dumps(landing)[:700])
    spots = landing.get("validSpots") or ([landing["root"]] if landing.get("valid") else [])
    if not check(bool(spots), "get_gravship offers a valid landing spot", landing):
        return
    placed = call("POST", "/v1/gravship/landing", {"x": spots[0]["x"], "z": spots[0]["z"], "requestId": "smoke-grav-place"})
    check(placed.get("data", {}).get("outcome") in ("placed", "unchanged"), "land_gravship places the landing area", placed)
    landed = call("POST", "/v1/gravship/landing", {"confirm": True, "requestId": "smoke-grav-land"})
    check(landed.get("data", {}).get("outcome") == "landing", "land_gravship confirm lands it", landed)
    for step in range(10):
        call("POST", "/v1/time/advance", {"hours": 1, "stopOn": ["death"], "requestId": "smoke-grav-after-%d" % step}, query={"waitSeconds": 20})
        ships = call("GET", "/v1/gravship").get("data", {})
        if ships.get("gravships") and not ships.get("flight"):
            break
    check(bool(ships.get("gravships")) and not ships.get("flight"), "the gravship stands on the new map", ships)


def bridge_up():
    try:
        call("GET", "/v1/game-context")
        return True
    except Exception:
        return False


main()
print("%d failed" % len(failures))
sys.exit(1 if failures else 0)
