// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wol.Engine.Flow;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes.Field;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The first areas' scripted battles, played: a new game's world for a prologue's character starts at a slot and field
/// (<c>--start=character:slot:field</c>, for example <c>ashley:23:28</c>; <c>-</c> keeps the prologue's own slot or field) and its scripts run as the
/// game runs them, a second's wait then Cross on every message window, the default names confirmed. Every scripted
/// battle is fought through the battle screen's own controls (Fight; a Heal Berry under 40 % HP, otherwise Attack on the
/// first enemy; Cross on each result line); it
/// must be won, and the scripts must go on after it, until the player has control or the slot hands over. A fault, a
/// lost battle or no battle at all fails the check. Arguments: <c>--install-root=</c>, <c>--start=</c>; <c>--walk=x:z</c>
/// walks the leader straight toward that point (map units) whenever the player has control before the first battle;
/// <c>--shoot</c> fires the leader's tool toward the walk's point once within reach (every second); <c>--talk</c> presses Cross toward the walk's point once within reach; <c>--warp=field:x:y:z[:slot]</c> moves the leader to that field and place once the player first has control (with a slot, that slot takes over at the field first);
/// <c>--at=x:y:z</c> places the leader there (map units) when the start field gives no place; <c>--choice=n</c> takes
/// the option n of the first choice or menu window (the cursor moves to it and the pick is taken at once); <c>--marker=record</c> only lists the fields whose markers place a record. <c>--slot-tasks=slot</c> lists the slot's task handlers with their fingerprints and their first code words (<c>--slot-tasks=all</c> for every slot), and
/// <c>--slot-code=slot:address:count</c> the slot's code words at an address (the retail code the project reads). <c>--main-game</c> plays the main
/// game: with <c>--chain=</c> the three prologues are played in one game and, instead of stopping where the last of
/// them enters slot 94, the run goes on into the story after the prologues, reporting each slot it reaches and each
/// battle it fights (the run ends after <c>--through=</c> frames). <c>--arrival</c> plays the chapter's arrival
/// at the village: the flag of the arrival (407) is set and the hall (slot 7's field 557) is entered again, as the
/// chapter-select menu's own pick of the chapter does, so that the slot's field program plays the arrival scene.
/// With a route (--route=village) the check goes on from the village: the party walks out of it to the headquarters' third floor.
/// With <c>--capture=DIR</c> the check writes its pictures as it plays (the name entry, the room the player has the
/// control in, and the lines of the town of Meria's own scene): <c>--capture-every=N</c> takes one every N frames
/// (600 by default), <c>--capture-frames=a,b,c</c> takes one at each of the frames and prints the camera and the
/// actors it sees, and <c>--camera-sweep=frame:p0:p1:pstep:d0:d1:dstep[:y0:y1:ystep]</c> takes the picture under
/// each pitch, distance and yaw of the grid at that frame (the reading aid for a room's camera).
/// <c>--catapult</c> plays the chapter's bomb scene: the flag of the scene (356) is set and the slot it is in (74)
/// is entered at its field (1336), as the enemy attack on the village hands over to it, so that the slot's own
/// dispatcher plays the scene: the party fights the living bomb, the catapult shoots the warship's monsters away
/// with it, and the scene hands over to the next slot (102). <c>--party=a,b,...</c> sets the current scenario's party
/// list (a reading aid: the party the story has when the check's scene is played).
/// <c>--escape</c> plays the scene after the catapult (slot 102): the party leaves the warship with Irving, and the
/// scene hands over to the next chapter (slot 16).
/// <c>--village</c> plays the next chapter's arrival in the village (slot 16): the flag the escape leaves
/// (1826) is set and the slot's own program plays the arrival, and the party walks out into the village.
/// <c>--pillar</c> plays the chapter's own scene (the Pillar scene): the party returns to the village, so that
/// the slot's dispatcher runs a second time and plays the scene the escape's flag (1826) names.
/// <c>--summit</c> plays the summit of the three nations (slot 63, field 568): the flag the King's scene leaves
/// (408) is set and the slot is entered, so that its dispatcher plays the Guild Galad Master's scene.
/// <c>--aircraft</c> plays the ambush on the enemy's Flying Machine (slot 74, field 687): the slot's own
/// program plays the scene, and the party storms the plane's interior with the assault anchor.
/// <c>--duel</c> plays the duel with Ptolomea (slot 35, field 583): the flag of the duel (362) is set, as the
/// power plants' code does, and the party walks onto the marker that starts the scene.
/// <c>--flight</c> plays the flight out of the Varukisas (slot 35, field 597): the party examines the spot in the
/// plane's cockpit room, which starts the scene, and the pendant scene that follows it in the next slot.
/// <c>--king</c> plays the King's scene after the pendant (slot 5, field 277): the flag the pendant scene leaves
/// (308) is set and the slot is entered, so that its dispatcher plays the scene.
/// <c>--tablets</c> plays the King's scene with the data tablets (slot 5, field 277): the flag that says the party
/// has the three tablets (1501) is set and the slot is entered, so that its dispatcher plays the scene.
/// <c>--road</c> plays the cutscene on the road to Damzen City (slot 28, field 186): the party walks the road
/// and examines the spot at its end (the slot's record 65), which starts the scene: Ashley hurries them on and
/// Lilka points out that Damzen City is to the southeast. The scene unlocks Damzen City (the flag 528) and hands
/// over to the world map (slot 0).
/// <c>--peddler</c> plays the event on the road to Damzen City (slot 28, field 185): the slot's dispatcher asks
/// whether to watch it (“Watch the event? View / Don't view”), and the event is the collapsed peddler the party
/// finds on the road, with Irving's communicator beeping in the middle of it.
/// <c>--damzen</c> plays the travel to Damzen City: the party is on the world map, where the road's cutscene has
/// unlocked the place (the flag 528), and talks to it, which walks the party onto the place and into the town
/// (slot 12, field 107), whose own program shows the town's name card and puts the party at its entrance.
/// <c>--doctor</c> plays the arrival in Damzen City (slot 12, field 118): the party finds the doctor with a broken
/// finger (the slot's record 52), the scene leaves the flag 7, and the party then walks onto the spot at the door
/// (the slot's record 26), which plays the leader's own arrival line.
/// <c>--school</c> plays the arrival in the Magic School: the party is on the world map, where Damzen City has
/// unlocked the place (the flag 533), and talks to it, which walks the party onto the place and into the school
/// (slot 17, field 765), where the chapter's scene plays at the door of the tunnel (the slot's record 2).
/// <c>--classroom</c> goes on from the arrival to Mr. McGregor's classroom: the party walks through the corridor's
/// own door (the slot's record 17) into the hall (field 780) and through the hall's door to the classroom (the
/// record 25) into the classroom (field 781), where McGregor (the record 46) briefs the party on the data
/// tablets, the energy plant and the theft that follows.
/// <c>--spellbomb</c> goes on from the classroom to the party's leaving the school: out of the classroom (the
/// record 26) into the corridor (field 782), back through the hall (780) to the street (771) and into the tunnel
/// (the record 1), where Lilka catches up with the party and gives Ashley the Spell Bomb; the tunnel's other
/// door (the record 31) leads to the world map.
/// <c>--gatebridge</c> goes on from the school to the Gate Bridge: the party stands at the gate on the world map (the
/// map's record 39, the east gate at (13584,-48,5184)) and faces it (the west), and the gate refuses ("Opening the
/// Gate Bridge is forbidden. / Sielje Region."). McGregor's Bridge Key (the item 371) is then used on the gate, as a
/// player uses it from the field menu, and the gate opens ("Opening the Gate Bridge / is permitted.", the flag 396);
/// the party then crosses into the bridge (slot 36, field 482).
/// <c>--bridge</c> goes on from the gate to the bridge itself: the party walks slot 36's chain of rooms from the east
/// gate house (the field 482) over the deck and the landings between (the fields 486 to 491) to the west gate house
/// (the field 494), where Liz and Ard wait for the party and Trask 2.0 waits in the arena (the field 1317); the west
/// gate house's own door opens onto the world map at the west gate (12032,-48,5184, facing the west).
/// </summary>
public partial class BossContracts : Node
{
    /// <summary>
    /// The slot's code words at an address, as the retail's image holds them: the reading aid the picture handler's
    /// copies are found with (the same code built at another address, with the slot's own globals).
    /// </summary>
    private static string SlotWords(Wol.Games.Wild2.Events.EventSlot slot, uint at, int count)
    {
        var words = new List<string>();
        for (int i = 0; i < count; i++)
        {
            int offset = (int)(at + (uint)(i * 4) - Wol.Games.Wild2.Events.EventSlot.Base);
            words.Add(offset >= 0 && offset + 4 <= slot.Image.Length
                ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(slot.Image.Span[offset..]).ToString("X8")
                : "--------");
        }
        return string.Join(' ', words);
    }

    /// <summary>
    /// The Millennium Puzzle (slot 25) from Lilka's control to switch 68, worked out from the room data and the
    /// footage: the south branch (fields 85, 87, 86, 89, 90, 92; switch 66), the west (94, 95, 98, 97, 99; switch 67)
    /// and the east (101, 104 with its floor switches pressed 3, 2, 1 and 3 times, 106; switch 68), then back in the
    /// village (slot 1): out of field 51 to field 32's record 64 and into field 40 to record 51, which starts the
    /// prologue's end. T: walk to a record
    /// and talk; P x:z: walk to a point; S: shoot a record; Z: stand for that many frames.
    /// </summary>
    /// <summary>
    /// Brad's walk on the world map from the forest's exit to T'Bok (<c>--map-walk=brad-tbok</c>): the signpost searched
    /// and read, west along the 40 terrace, down its slope to the 24 terrace, round the north of the hill (the map's
    /// terraces are 24 units apart, which the map's step rule does not climb), south along its west side, T'Bok searched
    /// for and entered from the north.
    /// </summary>
    private const string BradMapWalk = "10900:6800,11030:7020,S,11056:7070,T,11000:7120,10790:7120,10740:7115,10660:7065,10645:7040,10450:7040,10410:7080,10300:7135,10262:7170,10262:7590,10338:7625,S,10290:7560,10290:7585,T";

    /// <summary>
    /// Ashley's way through the Withered Ruins (slot 23) from her first control in field 7 to Kalivos, as the footage
    /// goes: into field 12's pit (the fall that drops her beside the Musketeer in field 13, who gives her the knife), back
    /// round through fields 15 and 16 to throw at switch 103 (door 104), fields 17, 18, 19 (its narrow east ledge), 17's
    /// upper level, 21 (switch 107, door 108), 23, 24, 15's bridge, 25, 26 (switch 109, struck by a knife bounced off the
    /// pillar behind it; door 110), 27 and 28. W x:z walks straight to a point.
    /// </summary>
    private const string AshleyRuinsRoute = "P288:432,P320:512,W320:640,T68,P480:432,P320:16,P32:32,P320:512,S103,P32:624,P320:752,P32:368,W64:584,W64:384,R0,W224:384,W224:60,W144:30,P608:496,P128:560,S107,P448:560,P224:16,P64:16,W80:336,W300:336,P320:400,P688:624,P80:256,S109,P384:496,P336:128,P128:64";

    /// <summary>
    /// Ashley's way back to the Health Official (actor 62 in field 7, who rests the party and lifts its statuses) from
    /// field 19's ledge and on again, which route step R takes when the leader has a lasting status that keeps HP from
    /// healing (disease, as field 19's Gagison gives) and no item cures it: fields 18, 17 and 12 north to 7, the talk,
    /// and back through 12, 17 and 18 to the ledge.
    /// </summary>
    private const string AshleyRestDetour = "W64:584,P141:620,P256:16,P320:16,P320:16,T62,P288:432,P32:624,P320:752,P32:368,W64:584,W64:384";

    /// <summary>
    /// The Gate Bridge's rooms (slot 36), in the order the party crosses them: the field the party is in, the exit
    /// it goes through (the marker of that room's touch area) and the fields that exit leads to. The east gate
    /// house is the field 482, where the gate's program leaves the party; the deck and the landings between are the
    /// fields 486 to 491; the west deck is the field 492 or the field 493, as the flag 766 (the bridge's control
    /// panel) names; the west gate house is the field 494, whose exit (the record 22) opens onto the world map (the
    /// slot 0). The exits and the fields they lead to were read from the installed slot 36's own programs: the
    /// record 2 of the field 482 enters the field 486 at (736,-160,320), the record 4 of the field 486 the field 487
    /// at (208,-64,80), the record 6 of the field 487 the field 488 at (736,-160,416), the record 8 of the field
    /// 488 the field 489 at (208,-64,80), the record 10 of the field 489 the field 490 at (736,-160,368), the record
    /// 12 of the field 490 the field 491 at (112,0,80), the record 14 of the field 491 the west deck at
    /// (736,-160,384), the record 18 of the field 492 and the record 20 of the field 493 the field 494 at
    /// (144,0,80), and the record 22 of the field 494 the world map at (12032,-48,5184). The exits themselves are
    /// the touch areas at the end of their rooms: the field 482's at (112,0,592), the field 486's at
    /// (736,-160,1616), the field 487's at (208,-64,416), the field 488's at (736,-160,1648), the field 489's at
    /// (208,-64,416), the field 490's at (736,-160,1696), the field 491's at (112,0,464), the west deck's at
    /// (736,-160,1664) and the field 494's at (144,0,592).
    /// </summary>
    private static readonly (int Field, int X, int Y, int Z, int[] Next)[] BridgeRooms =
    [
        (482, 112, 0, 592, [486]),
        (486, 736, -160, 1616, [487]),
        (487, 208, -64, 416, [488]),
        (488, 736, -160, 1648, [489]),
        (489, 208, -64, 416, [490]),
        (490, 736, -160, 1696, [491]),
        (491, 112, 0, 464, [492, 493]),
        (492, 736, -160, 1664, [494]),
        (493, 736, -160, 1664, [494]),
        (494, 144, 0, 592, [0]),
    ];

    /// <summary>
    /// Brad's way through the forest (slot 24) from field 58 to Gremalkin: fields 56, 57, 55, 62, 63, a detour through
    /// 64 and 65 to field 66's chest (record 30, the Kick Boots), back to 63, then 68 and 69, where a kick at the old
    /// support column (record 76) brings Brad across, and 70.
    /// </summary>
    private const string BradForestRoute = "P864:1120,P640:1376,P752:1120,P544:2080,P672:1760,P960:736,P432:512,P208:160,T30,P16:32,P16:176,P160:512,P480:1376,P336:1568,P584:428,S76,Z60,P544:2096,P368:768";

    /// <summary>The lines of the town of Meria's own scene (slot 3's field 186) that the footage shows, and the
    /// picture taken as each shows: the orphan who greets the player and the one who thanks them.</summary>
    private static readonly (string Phrase, string Name)[] MeriaSceneLines =
    [
        ("Hey, Dude!", "meria_town_greet.png"),
        ("Thank you for helping our dear", "meria_town_thanks.png"),
    ];

    /// <summary>The main game's opening (slot 3): the player wakes in Baker's room (field 207), goes down to the
    /// common room (fields 206 and 204), talks to the boy and walks into the touch record that plays the scene of the
    /// town of Meria (field 186). Each point is a door's touch area: the step is done when the room changes. Its last
    /// step is in the town: the leader walks off the bakery's doorstep to the orphans and talks to one of them (record
    /// 89, who asks for the favour). The first step is a straight walk and not the planner's way: the bed the player
    /// wakes in stands on the cell the leader gets up on, and the movement's side probes slide the leader west of it,
    /// so the planner's own way (a 16-unit step that has to end on the next cell) has none.</summary>
    private const string MainGameOpeningRoute = "W80:176,P128:112,T61,P112:48,T89,P1232:880,P194:238";

    /// <summary>
    /// The main game's inn (slot 3, field 207), where the innkeeper names his daughter: the player wakes in Baker's
    /// room, walks to the innkeeper (field 207's record 121, the object the Talk trigger names) and talks to him.
    /// The naming is the footage's 5570 s, the name entry with 'Name the innkeeper's daughter.' over the keyboard.
    /// </summary>
    private const string MainGameInnRoute = "Z600,T121";

    /// <summary>The innkeeper's own place in the inn's upstairs (field 207), where the naming stands.</summary>
    private const int InnkeeperX = 80, InnkeeperZ = 16;

    /// <summary>The favour of the town of Meria (slot 3): the orphans ask for the kitten that took their treasure;
    /// the leader climbs onto the roof of the town (the examined spot 113 in field 206), walks east along the roof to
    /// the touch area 116, which sets the kitten running, and chases it west along the north walkway of the roof to
    /// the touch area 117, where the kitten refuses to come down; the camera is turned at the kitten (the C step)
    /// and the touch area 118 photographs it, the roof man (record 85) promises his secret weapon, the leader climbs
    /// onto the roof again and chases the kitten a second time, when the touch area 117 catches it with the
    /// weapon, and the hole in the roof (the touch area 119) leads to the orphans' room, where the kitten is handed
    /// over.</summary>
    private const string FavourRoute = "W80:176,P128:112,T61,P112:48,T89,P1232:880,P144:240,T113,P1488:688,P624:560,C1727,P752:944,T85,P1232:880,P144:240,T113,P1488:688,P624:560,T85,P592:976,Z180,T86";

    private const string LilkaPuzzleRoute = "T2,T8,P656:784,S73,P560:624,S75,S77,T11,P304:784,S70,T12,P304:432,S80,P400:400,S80,P400:304,S80,T20,P656:608,S85,T24,P336:400,S92,T26,S66,T4,P400:592,S95,P400:656,S96,T31,T33,P432:336,S106,T38,P624:592,S103,T39,P336:368,W368:368,S109,T41,S67,T6,P912:656,S134,T48,P752:432,Z152,P784:400,P816:432,Z86,P784:400,P752:368,Z20,P784:400,P816:368,Z152,P784:400,Z200,T52,P624:368,S137,T54,S68,P240:96,T64,P1008:432,T51";
    /// <summary>The conferment ceremony: the favour of the town of Meria, then the walk across the world map to the
    /// Sword Cathedral's place (the map's record 24 at (13520, 12224), whose entry leads into the ceremony in slot 97).
    /// The route ends at that place: the ceremony itself and the walk out of it are driven by the story's own warps
    /// (slot 97's interior, then on to slot 26), not by walked steps, so the tail the earlier draft carried — the
    /// interior's door at (400, 112), the plaza's record 3, the lane's record 1 — never ran against the world map the
    /// player is actually on when T24 fires. The exit below fires once the route is done and the player stands on the
    /// world map (slot 0, field 0), which is where T24 leaves them.</summary>
    private const string CathedralRoute = FavourRoute + ",T24";
    /// <summary>
    /// The Crest Sorceress of Meria (slot 3): the scene the town's common room plays once the Sir Valeria visit
    /// has set flag 132 (the walk down from Baker's room and the touch area 23 that plays it), the walk back into
    /// the town (the same touch area, which now leads to the town itself) and the walk to the touch area 1 that
    /// leaves for the world map, whose town's place leads to slot 4's field 210 now that the scene has set flag 133.
    /// </summary>
    private const string CrestSorceressRoute = "W80:176,P128:112,P112:48,P112:48,P1008:432,T7";

    /// <summary>The chapter's landing room (slot 7's field 536) and the way into the chapter: the shopkeeper's
    /// shop (record 137), the door to field 574 (record 101) and its door to the chapter's own room 550 (record 105),
    /// and the man who tells of Filgaia (record 77).</summary>
    private const string ChapterRoomRoute = "T137,P192:64,P176:112,T77";

    /// <summary>
    /// The headquarters' lift: the lobby's lift door (record 6 at (160,-32,384)) and the car beyond it. The
    /// door's program runs the lift, which asks for a floor with a menu.
    /// </summary>
    private const string LiftRoute = "P160:384";

    /// <summary>The way out of the village (slot 7's field 564): the party walks east around the square's pit and
    /// south to the village's south end, where the touch record 32 (at (160, -32, 304)) leads to the headquarters'
    /// third floor (field 563); then the party walks south to that floor's south door (the touch record 30, at
    /// (352, -32, 416)), which plays the chapter's next scene: the enemy attack on the village.</summary>
    private const string VillageRoute = "P240:128,P240:272,P160:272,W160:304,W352:416";

    /// <summary>
    /// The floors the headquarters' lift serves, in the order of its menu's options: the field, the man on it and
    /// a phrase of his line. The third floor (563) has the man who names the parlor and the private rooms, the
    /// second (552) the observer of Raline, and the lobby (550) the man of Filgaia.
    /// </summary>
    private static readonly (int Field, int Man, string Phrase)[] LiftFloors =
    {
        (563, 79, "Here on the 3rd floor"),
        (552, 78, "Before I joined ARMS"),
        (550, 77, "Filgaia"),
    };

    private static readonly InputEventAction Down = new() { Action = "ps_down", Pressed = true };
    private static readonly InputEventAction Up = new() { Action = "ps_up", Pressed = true };
    private static readonly InputEventAction Cross = new() { Action = "ps_cross", Pressed = true }, StartButton = new() { Action = "ps_start", Pressed = true };
    private const long FrameLimit = 60L * 900;
    /// <summary>The event slot every prologue's ending enters once all three have been played (slot 70 +0x1709, slot 2
    /// +0x3366, slot 93 +0x1D72 test flags 1002–1004 and enter it instead of asking for CHARACTER SELECT).</summary>
    private const int AfterProloguesSlot = 94;
    /// <summary>The slot the main game's story runs in, after the prologues' ending hands over to it.</summary>
    private const int MainGameSlot = 3;

    /// <summary>The way over the room's ground to a point, or null when the ground has none: the route check's
    /// planner. A point on a marker (a door) is planned to that marker, so the walk ends where the touch area is.</summary>
    private static List<(int X, int Z)>? Plan(FieldScene scene, int x, int z, int record = -1)
    {
        var host = scene.Host;
        var room = scene.Room.Room;
        if (room == null) return null;
        // A point with no record of its own: the marker it stands on, a touch or talk one first.
        if (record < 0)
        {
            var near = room.Markers.Where(m => Math.Abs(m.X - x) <= 64 && Math.Abs(m.Z - z) <= 64).ToList();
            var door = near.FirstOrDefault(m => host.Slot is { } slot && m.Record < slot.Records.Length
                && slot.Records[m.Record] is { Trigger: Wol.Games.Wild2.Events.EventTrigger.Touch or Wol.Games.Wild2.Events.EventTrigger.Talk });
            var pick = door.Record >= 0 ? door : (near.Count > 0 ? near[0] : default);
            record = pick.Record;
            x = pick.Record >= 0 ? pick.X : x; z = pick.Record >= 0 ? pick.Z : z;
        }
        int mx = x, mz = z;
        foreach (int reach in new[] { 16, 48 })
        {
            try
            {
                var path = FieldRouteContracts.Path(scene, new Wol.Games.Wild2.Field.RoomMarker((short)mx, (short)(host.World.Leader.Position.Y >> 8), (short)mz, (short)record), record, reach: reach, jumps: true);
                GD.Print($"BOSS_MAP: the way to ({mx}, {mz}) in field {room.Index}: {string.Join(" ", path.Select(p => $"({p.X},{p.Z})"))}");
                return path;
            }
            catch (Exception error)
            {
                if (reach == 48) GD.Print($"BOSS_MAP: no way over the ground of field {room.Index} to ({mx}, {mz}): {error.Message}");
            }
        }
        return null;
    }

    /// <summary>
    /// A choice or menu window takes the wanted option: the cursor moves to it (the d-pad wraps round) and the
    /// pick is taken at once. The option taken is left in <paramref name="taken"/>. The window reads the pad, so
    /// the walk's direction would move the cursor: a player stops walking while the window is up.
    /// </summary>
    private static bool TakeChoice(FieldHost host, ref int wanted, ref int taken)
    {
        if (wanted < 0 || host.Messages.Choice < 0) return false;
        host.PadOverride = FieldPad.None;
        if (host.Messages.Choice != wanted)
        {
            host.Messages.Press(wanted < host.Messages.Choice ? Up : Down);
            return true;
        }
        taken = host.Messages.Choice;
        host.Messages.Press(Cross);
        wanted = -1;
        return true;
    }

    /// <summary>The actors the running animation-end tasks watch, with their frame bytes.</summary>
    private static string Watched(FieldHost host)
    {
        var overlay = host.World.Overlay;
        var parts = new List<string>();
        for (int record = 0; record < overlay.Tasks.Length; record++)
        {
            if (overlay.Tasks[record] == 0) continue;
            int id = overlay.RecordWords[record, 2];
            var actor = host.World.Actors.FirstOrDefault(a => a.Id == id);
            string handler = Wol.Games.Wild2.Events.FieldOverlay.TaskHandlerFingerprint(host.Slot, overlay.Tasks[record]) is { } known
                ? Wol.Games.Wild2.Events.FieldOverlay.TaskHandlerName(known) ?? "?" : "?";
            parts.Add($"task {overlay.Tasks[record]} record {record} param {id} ({handler})" + (actor == null ? "" : $" actor frame {actor.AnimationByte21}/{actor.AnimationByte22}"));
        }
        return string.Join(", ", parts);
    }

    public override void _Ready() => CallDeferred(MethodName.Run);

    private async void Run()
    {
        try
        {
            var content = GetNode<RetailContent>("/root/RetailContent");
            if (!content.Installed) throw new InvalidOperationException(content.Failure);
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--marker=", StringComparison.Ordinal)) is { } marker)
            {
                // --marker=record prints the fields whose markers place that record.
                int wanted = int.Parse(marker["--marker=".Length..]);
                for (int field = 0; field < content.StageMap.Count; field++)
                {
                    FieldRoom room;
                    try { room = content.StageMap.Room(field); } catch (Exception) { continue; }
                    foreach (var m in room.Markers.Where(m => m.Record == wanted)) GD.Print($"MARKER: field {field} places record {wanted} at ({m.X}, {m.Y}, {m.Z})");
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--slot-records=", StringComparison.Ordinal)) is { } slotSpec)
            {
                // --slot-records=slot: the slot's record table.
                var slot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), int.Parse(slotSpec["--slot-records=".Length..]));
                foreach (var r in slot.Records)
                    GD.Print($"SLOTRECORD {r.Index} model {r.Model} kind 0x{r.Kind:X2} flags 0x{r.Flags:X4} entry {r.Entry} area 0x{r.Area:X4} state {r.StateFlag} hide {r.HideFlag} value {r.Value} trigger {r.Trigger}");
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--slot-code=", StringComparison.Ordinal)) is { } codeSpec)
            {
                // --slot-code=slot:address:count: the slot's code words at an address.
                var codeParts = codeSpec["--slot-code=".Length..].Split(':');
                var codeSlot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), int.Parse(codeParts[0]));
                uint at = Convert.ToUInt32(codeParts[1], 16);
                int count = int.Parse(codeParts[2]);
                for (int i = 0; i < count; i++)
                {
                    uint address = at + (uint)(i * 4);
                    int offset = (int)(address - Wol.Games.Wild2.Events.EventSlot.Base);
                    uint word = offset >= 0 && offset + 4 <= codeSlot.Image.Length
                        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(codeSlot.Image.Span[offset..]) : 0;
                    GD.Print($"CODE {address:X8} {word:X8}");
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--slot-tasks=", StringComparison.Ordinal)) is { } taskSpec)
            {
                // --slot-tasks=slot: every task id's handler address, its fingerprint and its first code words;
                // --slot-tasks=all: the same for every slot, so a routine copied into many slots can be found.
                var wanted = taskSpec["--slot-tasks=".Length..];
                var installation = new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot);
                foreach (int slotIndex in wanted == "all" ? Enumerable.Range(0, 120) : [int.Parse(wanted)])
                {
                    Wol.Games.Wild2.Events.EventSlot taskSlot;
                    try { taskSlot = Wol.Games.Wild2.Events.EventSlot.Read(installation, slotIndex); }
                    catch (Exception) { continue; }
                    GD.Print($"SLOT {slotIndex}");
                    for (int id = 1; id < 64; id++)
                    {
                        if (taskSlot.TaskHandler(id) is not { } address) continue;
                        GD.Print($"SLOTTASK {id} {address:X8} fingerprint {taskSlot.NativeFingerprint(address)?.ToString("x16") ?? "none"} code {SlotWords(taskSlot, address, 4)}");
                    }
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--slot-listing=", StringComparison.Ordinal)) is { } allSpec)
            {
                // --slot-listing=slot: every entry program's instructions, in order, with the entry number.
                var allSlot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), int.Parse(allSpec["--slot-listing=".Length..]));
                var allCompiler = new Wol.Games.Wild2.Events.EventCompiler(allSlot);
                for (int entry = 0; entry < allSlot.Entries.Length; entry++)
                {
                    // The compiler keeps its listing across entries, so only the instructions this entry adds are printed.
                    int listed = allCompiler.Listing.Count;
                    allCompiler.CompileEntry(allSlot.Entries[entry]);
                    GD.Print($"SLOTENTRY {entry} offset {allSlot.Entries[entry]:X5}");
                    foreach (var (offset, opcode, bytes) in allCompiler.Listing.Skip(listed))
                        GD.Print($"SLOTLIST {entry} {offset:X5} op {opcode:X2} bytes {Convert.ToHexString(bytes)}");
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--natives=", StringComparison.Ordinal)) is { } nativeSpec)
            {
                // --natives=slot: every native call in the slot, with the fingerprint of its routine and the name bound to it.
                var allSlot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), int.Parse(nativeSpec["--natives=".Length..]));
                var allCompiler = new Wol.Games.Wild2.Events.EventCompiler(allSlot);
                for (int entry = 0; entry < allSlot.Entries.Length; entry++) allCompiler.CompileEntry(allSlot.Entries[entry]);
                foreach (var site in allCompiler.ResolvedNatives.Concat(allCompiler.UnresolvedNatives).OrderBy(s => s.Address))
                    GD.Print($"NATIVE slot {site.Slot} address {site.Address:X8} fingerprint {site.Fingerprint?.ToString("x16") ?? "none"} name {Wol.Games.Wild2.Events.EventCompiler.NativeName(site.Fingerprint ?? 0) ?? "unresolved"}");
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--listing=", StringComparison.Ordinal)) is { } listSpec)
            {
                // --listing=slot:entry: the instructions of the slot's entry program, in order.
                var parts3 = listSpec["--listing=".Length..].Split(':').ToArray();
                var slot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), int.Parse(parts3[0]));
                var compiler = new Wol.Games.Wild2.Events.EventCompiler(slot);
                // --listing=slot:all: every entry of the slot, each with its own program.
                foreach (int entry in parts3[1] == "all" ? Enumerable.Range(0, slot.Entries.Length) : [int.Parse(parts3[1])])
                {
                    compiler.CompileEntry(slot.Entries[entry]);
                    GD.Print($"ENTRY {entry}");
                    foreach (var (offset, opcode, bytes) in compiler.Listing)
                        GD.Print($"LISTING {offset:X5} op {opcode:X2} bytes {Convert.ToHexString(bytes)}");
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--records=", StringComparison.Ordinal)) is { } listing)
            {
                // --records=slot:field: the field's markers with their slot records (kind, model, flags, entry, area).
                var parts2 = listing["--records=".Length..].Split(':').Select(int.Parse).ToArray();
                var slot = Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), parts2[0]);
                var room = content.StageMap.Room(parts2[1]);
                // The room's ground heights (the highest face, objects aside) on a 16-unit grid around the markers.
                // --fine=x:z: the ground from --level on a 4-unit grid 32 units around (x, z).
                if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--fine=", StringComparison.Ordinal)) is { } fine && room.Collision is { } fineCollision)
                {
                    var c = fine["--fine=".Length..].Split(':').Select(int.Parse).ToArray();
                    int fineLevel = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--level=", StringComparison.Ordinal)) is { } fl ? int.Parse(fl["--level=".Length..]) : -1000;
                    for (int fz = c[1] + 32; fz >= c[1] - 32; fz -= 4)
                        GD.Print($"FINE z {fz,4}: " + string.Join(" ", Enumerable.Range(0, 17).Select(k => fineCollision.Ground(c[0] - 32 + 4 * k, fineLevel, fz, RoomCollision.MoveReach, out _, out _, objects: false) is int h ? $"{-h,3}" : "  .")));
                }
                // --ground=x:z: the ground under a point at several levels (with the objects), and the solids over it.
                if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--ground=", StringComparison.Ordinal)) is { } gp && room.Collision is { } gc)
                {
                    var c = gp["--ground=".Length..].Split(':').Select(int.Parse).ToArray();
                    foreach (int gl in new[] { -64, -96, -128, -160, -192, -224, -1000 })
                        GD.Print($"GROUND ({c[0]},{c[1]}) level {gl,5}: " + (gc.Ground(c[0], gl, c[1], gl == -1000 ? 2000 : RoomCollision.MoveReach, out _, out _, objects: true) is int h ? $"{h}" : "none"));
                    foreach (var s in gc.Solids.Where(s => Math.Abs(s.X - c[0]) < s.HalfX + 64 && Math.Abs(s.Z - c[1]) < s.HalfZ + 64))
                        GD.Print($"SOLID at ({s.X},{s.Base}..{s.Top}) x {s.HalfX} z {s.HalfZ}");
                }
                // --walk=x:y:z:dir:steps: the leader walking from a point with the movement rules (dir 4 is +x, 0 is +z).
                if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--walk=", StringComparison.Ordinal)) is { } wk && room.Collision is { } wc)
                {
                    var c = wk["--walk=".Length..].Split(':').Select(int.Parse).ToArray();
                    int wx = c[0], wy = c[1], wz = c[2], dir = c[3], steps = c[4];
                    var walker = new Wol.Games.Wild2.Field.LeaderMovement { Facing = dir };
                    int x = wx << 8, y = wy << 8, z = wz << 8;
                    for (int i = 0; i < steps; i++)
                    {
                        bool moved = walker.Step(ref x, ref y, ref z, new Wol.Games.Wild2.Field.FieldPad(dir, false, false), 0, wc, null);
                        GD.Print($"WALK {i}: at ({x >> 8},{y >> 8},{z >> 8}) moved {moved} blocked {walker.Blocked} oops {walker.Oops}");
                        if (!moved && walker.Blocked != Wol.Games.Wild2.Field.LeaderBlock.None) break;
                    }
                }
                // --level=y: the ground as the movement sees it from height y (whole units, negative up), else the top.
                int level = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--level=", StringComparison.Ordinal)) is { } lv ? int.Parse(lv["--level=".Length..]) : -1000;
                if (room.Collision is { } heights && (room.Markers.Count > 0 || OS.GetCmdlineUserArgs().Contains("--mesh")))
                {
                    // --mesh: the whole room, from its mesh's corners, not only the markers' stretch.
                    var corners = room.Mesh?.Vertices ?? [];
                    int x0 = room.Markers.Count > 0 && !OS.GetCmdlineUserArgs().Contains("--mesh") ? room.Markers.Min(m => (int)m.X) / 16 * 16 - 96 : corners.Count > 0 ? corners.Min(v => (int)v.X) / 16 * 16 : 0;
                    int x1 = room.Markers.Count > 0 && !OS.GetCmdlineUserArgs().Contains("--mesh") ? room.Markers.Max(m => (int)m.X) + 96 : corners.Count > 0 ? corners.Max(v => (int)v.X) / 16 * 16 + 16 : 0;
                    int z0 = room.Markers.Count > 0 && !OS.GetCmdlineUserArgs().Contains("--mesh") ? room.Markers.Min(m => (int)m.Z) / 16 * 16 - 32 : corners.Count > 0 ? corners.Min(v => (int)v.Z) / 16 * 16 : 0;
                    int z1 = room.Markers.Count > 0 && !OS.GetCmdlineUserArgs().Contains("--mesh") ? room.Markers.Max(m => (int)m.Z) + 32 : corners.Count > 0 ? corners.Max(v => (int)v.Z) / 16 * 16 + 16 : 0;
                    GD.Print($"HEIGHTS x from {x0} by 16 to {x1}");
                    for (int gz = z1 / 16 * 16; gz >= z0; gz -= 16)
                        GD.Print($"HEIGHTS z {gz,4}: " + string.Join(" ", Enumerable.Range(0, (x1 - x0) / 16 + 1).Select(k => heights.Ground(x0 + 16 * k, level, gz, level == -1000 ? 2000 : RoomCollision.MoveReach, out _, out _, objects: false) is int h ? $"{-h,3}" : "  .")));
                }
                if (OS.GetCmdlineUserArgs().Contains("--all-markers"))
                    foreach (var m in room.Markers)
                    {
                        string kind = "-", trigger = "-", area = "-", model = "-", state = "-", entry = "-";
                        if (m.Record >= 0 && m.Record < slot.Records.Length)
                        {
                            var r = slot.Records[m.Record];
                            kind = (r.Kind & 0x80) != 0 ? "object" : (r.Kind & 0x40) != 0 ? "actor" : "area";
                            trigger = r.Trigger.ToString(); area = r.Area.ToString("X4"); model = r.Model.ToString(); state = r.StateFlag.ToString(); entry = r.Entry.ToString();
                        }
                        GD.Print($"MARKER: record {m.Record} at ({m.X}, {m.Y}, {m.Z}) gem {m.GemFlag:X2} kind {kind} trigger {trigger} area {area} model {model} state {state} entry {entry}");
                    }
                foreach (var m in room.Markers.Where(m => m.Record >= 0 && m.Record < slot.Records.Length))
                {
                    var r = slot.Records[m.Record];
                    string bounds = "";
                    if (room.Models is { } models && r.Model >= 0 && r.Model < models.Count && models.Vertices(r.Model) is { Length: > 0 } vs)
                        bounds = $" model bounds x {vs.Min(v => v.X)}..{vs.Max(v => v.X)} y {vs.Min(v => v.Y)}..{vs.Max(v => v.Y)} z {vs.Min(v => v.Z)}..{vs.Max(v => v.Z)}";
                    // Section 2 (resource 202): 24 bytes a record; +0..2 signed position offsets, +3..5 box offsets, +6..8 box sizes.
                    var descriptors = room.Sections[2];
                    if (m.Record * 24 + 24 <= descriptors.Length)
                        bounds += $" descriptor {Convert.ToHexString(descriptors, m.Record * 24, 24)}";
                    GD.Print($"RECORD:{bounds} {m.Record} at ({m.X},{m.Y},{m.Z}) kind 0x{r.Kind:X2} model {r.Model} flags 0x{r.Flags:X4} entry {r.Entry} area 0x{r.Area:X4} state {r.StateFlag} hide {r.HideFlag} alt {r.AltModel} value {r.Value} trigger {r.Trigger}");
                }
                GetTree().Quit(0);
                return;
            }
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--banks=", StringComparison.Ordinal)) is { } banks)
            {
                // --banks=f,f,...: each field's motion banks and their sequence counts.
                foreach (int field in banks["--banks=".Length..].Split(',').Select(int.Parse))
                {
                    var room = content.StageMap.Room(field);
                    GD.Print($"BANKS: field {field}: " + string.Join(", ", Enumerable.Range(0, FieldRoom.Banks).Select(b => $"{b}: {room.MotionBanks[b]?.Sequences.Count.ToString() ?? "-"}")));
                }
                GetTree().Quit(0);
                return;
            }
            string spec = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--start=", StringComparison.Ordinal))?["--start=".Length..] ?? "ashley:72:254";
            var parts = spec.Split(':');
            var character = Enum.Parse<Protagonist>(parts[0], ignoreCase: true);
            var prologue = content.Prologues[(int)character];
            var start = prologue with { Slot = parts[1] == "-" ? prologue.Slot : int.Parse(parts[1]), Field = parts[2] == "-" ? prologue.Field : int.Parse(parts[2]) };
            var scene = new FieldScene();
            AddChild(scene);
            var host = scene.Host;
            host.Manual = true;
            host.OutputSize = new Vector2I(640, 480);
            // --resume=N: the game saved in block N of the card (--memory-card=DIR) goes on instead of a new game.
            var card = Wol.Games.Wild2.Runtime.MemoryCard.InSlot1();
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--resume=", StringComparison.Ordinal)) is { } resume)
                scene.Resume(card.Read(int.Parse(resume["--resume=".Length..]) - 1) ?? throw new InvalidOperationException($"no saved game in block {resume["--resume=".Length..]}"));
            else scene.Begin(start);
            // A game saved at a prologue's end goes on at CHARACTER SELECT: choose (--next=name, else the front card).
            for (int wait = 0; scene.Select.Visible && wait < 3000; wait++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (scene.Select.Current != Wol.Games.Wild2.Scenes.Title.CharacterSelect.Phase.Choosing || wait % 30 != 29) continue;
                string? wanted = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--next=", StringComparison.Ordinal))?["--next=".Length..];
                bool front = wanted == null || string.Equals(scene.Select.Front.Character.ToString(), wanted, StringComparison.OrdinalIgnoreCase);
                GD.Print($"BOSS_RESUME: CHARACTER SELECT offers {string.Join(", ", scene.Select.Choices.Select(c => c.Character))}, front {scene.Select.Front.Character}");
                scene.Select.Press(new InputEventAction { Action = front ? "ps_cross" : "ps_left", Pressed = true });
            }
            // --save=N: the Save screen saves to block N (Save, block N, Yes), then is left with Circle.
            int saveBlock = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--save=", StringComparison.Ordinal)) is { } saveSpec ? int.Parse(saveSpec["--save=".Length..]) - 1 : -1;
            int? savedTo = null;
            scene.SaveScreen.Saved += block => { savedTo = block; GD.Print($"BOSS_SAVED: block {block + 1}: {card.Read(block)}"); };
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--at=", StringComparison.Ordinal)) is { } placed)
            {
                var p = placed["--at=".Length..].Split(':').Select(int.Parse).ToArray();
                host.World.Leader.Position.Set(p[0] << 8, p[1] << 8, p[2] << 8);
            }
            // --party-level=N: the party is at level N (a reading aid). The chapter's boss battle expects the
            // party at the level its formation names (the formation's level 200 means a mean party level of 20),
            // and the longplay has not played the chapter's battles that level it, so the check can put the party
            // there before the scene's fight.
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--party-level=", StringComparison.Ordinal)) is { } partyLevel)
            {
                int level = int.Parse(partyLevel["--party-level=".Length..]);
                for (int c = 0; c < host.World.Characters.Length; c++)
                    host.World.Characters[c] = FieldCharacter.Begin(c, level, content.NewGame.EquipmentOf(c), content.NewGame.ToolsOf(c),
                        content.Growth, content.ItemStats, () => host.World.NextRandom(0x8000));
            }
            // --party=a,b,...: the current scenario's party list (a reading aid: the party the story has when the
            // check's scene is played); the places take the members in order and the rest are empty.
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--party=", StringComparison.Ordinal)) is { } partySpec)
            {
                var members = partySpec["--party=".Length..].Split(',').Select(int.Parse).ToArray();
                var places = new int[6];
                Array.Fill(places, -1);
                for (int i = 0; i < members.Length && i < places.Length; i++) places[i] = members[i];
                host.World.SetScenarioParty(places);
            }
            // --set-flags=a,b,...: those game flags are set as play starts (a reading aid: the world map's later skies).
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--set-flags=", StringComparison.Ordinal)) is { } setFlags)
                foreach (var flag in setFlags["--set-flags=".Length..].Split(',')) host.World.Flags[int.Parse(flag)] = 1;
            // --mission: the squad's mission. The town of Meria plays its mission scene (slot 4 entry 153) when
            // flag 1836 is set (the code of slot 7 sets it), and the scene sends the squad to Valeria Chateau. The
            // flag is set here and the field is entered again, so the field program sees it, as when the player
            // comes back to the town.
            bool mission = OS.GetCmdlineUserArgs().Contains("--mission");
            if (mission)
            {
                host.World.Flags[1836] = 1;
                host.Enter(host.Slot!, scene.Room.Room!.Index);
            }
            // --arrival: the chapter's arrival at the village. The chapter-select menu's pick of the chapter sets the
            // flag of the arrival (407) and enters the hall (slot 7's field 557); the slot's field program (the
            // chapter's dispatcher) plays the arrival scene when the flag is set: the party arrives in the village
            // (field 564), where Irving is, and the scene sets the flags of his presence (1867) and of the arrival
            // (309). The flag is set here and the field is entered again, so the field's own program sees it.
            bool arrival = OS.GetCmdlineUserArgs().Contains("--arrival");
            if (arrival)
            {
                if (host.Slot?.Index != 7) throw new InvalidOperationException($"the arrival needs the chapter's slot (7), not {host.Slot?.Index}");
                host.World.Flags[407] = 1;
                host.Enter(host.Slot!, 557);
            }

            // --catapult: the chapter's bomb scene (slot 74). The enemy attack on the village hands over to the slot's
            // field 1336 with the flag of the scene (356) set, and the slot's own dispatcher then plays it: the party
            // fights the living bomb in field 681, the catapult shoots the warship's monsters away with it, and the
            // scene hands over to the next slot (102, field 622). The flag is set here and the field is entered, so
            // that the slot's own program sees it, as when the attack hands over.
            bool catapult = OS.GetCmdlineUserArgs().Contains("--catapult");
            if (catapult && !arrival)
            {
                host.World.Flags[356] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 74), 1336);
            }

            // --escape: the scene after the catapult (slot 102). The bomb scene ends by entering it, and its own
            // program plays it: the party leaves the warship with Irving, who is hurt, and the scene hands over to
            // the next chapter (slot 16, field 429) with the flag 1826. The field is entered here, as the bomb
            // scene enters it.
            bool escape = OS.GetCmdlineUserArgs().Contains("--escape");
            if (escape)
            {
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 102), 622);
            }

            // --village: the next chapter's arrival in the village (slot 16). The escape (slot 102) leaves
            // the flag 1826 and hands the party over to the field 429, and the slot's own program plays the
            // arrival there: the party comes home, the chief of the village tells of Sabrina and the Pillars, and
            // the party walks out into the village (field 423). The flag is set here and the field is entered, so
            // that the slot's own program sees it, as when the escape hands over. The field is entered only
            // when the run is not already in it: the slot's program plays the arrival on its first entry,
            // and a second entry would take the next branch of its dispatcher (the chapter's own scene, the one
            // the chief's later talk plays).
            bool villageArrival = OS.GetCmdlineUserArgs().Contains("--village");
            if (villageArrival)
            {
                host.World.Flags[1826] = 1;
                if (host.Slot?.Index != 16 || scene.Room.Room?.Index != 429)
                    host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 16), 429);
            }
            // --pillar: the chapter's own scene, the Pillar scene (slot 16). The slot's dispatcher (its entry 0)
            // plays one of its one-shot branches a run: the arrival (the flag 775, which that branch sets) on the
            // first, and the scene the escape's flag 1826 names (the chief's announcement that <Tim> is the perfect
            // Pillar) on the next. The run that plays it is the party's return to the village, which enters the slot
            // again; the check enters it again when the arrival has played, so that the dispatcher runs a second time.
            bool pillar = OS.GetCmdlineUserArgs().Contains("--pillar");
            if (pillar)
            {
                host.World.Flags[1826] = 1;
                if (host.Slot?.Index != 16 || scene.Room.Room?.Index != 429)
                    host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 16), 429);
            }
            // --summit: the summit of the three nations (slot 63, field 568). The King's scene (slot 5) leaves the
            // flag 408 and hands over to this field, whose own program (the dispatcher) plays the Guild Galad
            // Master's scene: the Master refuses to accept ARMS's cross-border rights, the King and the Queen argue
            // with him, and Kate's call (the enemy aircraft Varukisas) ends the meeting. The flag is set here and
            // the slot entered, so that the dispatcher sees it, as when the King's scene hands over.
            bool summit = OS.GetCmdlineUserArgs().Contains("--summit");
            if (summit)
            {
                host.World.Flags[408] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 63), 568);
            }
            // --aircraft: the ambush on the enemy's Flying Machine (slot 74, field 687). The summit's scene hands
            // over to this field, whose own program (the dispatcher) plays the scene when no other scene of the slot
            // is pending (the flags 658, 659 and 356 are clear): Irving calls the first battle formation, the party
            // goes aboard the assault anchor and storms the plane's interior (field 686).
            bool aircraft = OS.GetCmdlineUserArgs().Contains("--aircraft");
            // --duel: the duel with Ptolomea (slot 35, field 583). The enemy's plane (the Varukisas) is the
            // slot's own place: the party walks its deck, where Ptolomea waits for them. The duel is armed by
            // the power plants' code (the flags 466 to 468), which sets the flag of the duel (362); the marker
            // that starts it is the slot's record 6, which the party walks onto. The flag is set here and the
            // slot is entered at its field (583), as the code does, so that the marker is there.
            bool duel = OS.GetCmdlineUserArgs().Contains("--duel");
            if (duel)
            {
                host.World.Flags[362] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 35), 583);
            }
            // --flight: the flight out of the Varukisas (slot 35, field 597). The party is in the plane's cockpit
            // room, and the spot there (the slot's record 38) is what Brad flies out of: the scene ends with the
            // hand-over to the next slot (98, field 857, where the pendant is).
            bool flight = OS.GetCmdlineUserArgs().Contains("--flight");
            if (flight)
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 35), 597);
            // --king: the King's scene after the pendant (slot 5, field 277). The pendant scene leaves the flag
            // 308, and the slot's dispatcher plays its own scene for it: the King gloating about the Guild Galad
            // Master, and Irving setting the party to look for Odessa's data tablets with the Hovercraft.
            bool king = OS.GetCmdlineUserArgs().Contains("--king");
            if (king)
            {
                host.World.Flags[308] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 5), 277);
            }
            // --tablets: the King's scene with the data tablets (slot 5, field 277). The party brings the three
            // tablets of the Varukisas back to Meria Boule (the flag 1501), and the slot's dispatcher plays the
            // scene: the King asks how the tablets can be read, Irving wants Sielje's technology, and the King
            // sends the party to the coal tunnel at Damzen City. The scene hands over to the world map (slot 0).
            bool tablets = OS.GetCmdlineUserArgs().Contains("--tablets");
            if (tablets)
            {
                host.World.Flags[1501] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 5), 277);
            }
            // --road: the cutscene on the road to Damzen City (slot 28, field 186). The party leaves the bureau and
            // walks the road; the spot at the end of it (the slot's record 65) starts the scene: Ashley hurries
            // them on and Lilka points out that Damzen City is to the southeast. The scene unlocks Damzen City
            // (the flag 528) before it hands over to the world map (slot 0). The slot's dispatcher puts the party
            // at the road's first room (field 174), so the check warps them to the spot's room.
            bool road = OS.GetCmdlineUserArgs().Contains("--road");
            if (road)
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 28), 174);
            // --peddler: the event on the road to Damzen City (slot 28, field 185). The slot's dispatcher asks
            // whether to watch it (the flag 1023, the story's own flag, says one is pending) and the event is the
            // collapsed peddler the party finds on the road: Brad says nothing is life-threatening, and Irving's
            // communicator beeps in the middle of it. The scene leaves the flag 1000 (the communicator's call) and
            // the flag 100 (the peddler has been found).
            bool peddler = OS.GetCmdlineUserArgs().Contains("--peddler");
            if (peddler)
            {
                host.World.Flags[1023] = 1;
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 28), 185);
            }
            // --damzen: the travel to Damzen City. The party's on the world map, where the road's cutscene has
            // unlocked the place (the flag 528), and talks to it (the map's record 9): the place's program walks
            // the party onto the place and enters the town (slot 12, field 107), whose dispatcher shows the town's
            // name card and puts the party at its entrance (480,0,48).
            bool damzen = OS.GetCmdlineUserArgs().Contains("--damzen");
            if (damzen) host.World.Flags[528] = 1;
            // --doctor: the arrival in Damzen City (slot 12, field 118). The party talks to the doctor (the
            // slot's record 52, at (176,-32,80)): his program is a chain of one-shot branches, one for each of the
            // party's visits, and the first of them is the scene of the broken finger. It leaves the flag 7 (the
            // party has been here), and the party then walks onto the spot at the door (the slot's record 26, at
            // (80,-32,112)), which plays the leader's own arrival line.
            // --school: the travel to the Magic School. The party is on the world map, where Damzen City has
            // unlocked the place (the flag 533), and talks to it, which walks the party onto the place and into
            // the school (slot 17, field 765), whose own program opens the chapter.
            bool school = OS.GetCmdlineUserArgs().Contains("--school");
            // --classroom: the arrival in the Magic School and the walk on to Mr. McGregor's classroom. The party
            // plays the chapter's scene at the door of the tunnel, walks through the corridor's own door (the
            // slot's record 17) into the hall (field 780) and through the hall's door to the classroom (the
            // record 25) into the classroom (field 781), where McGregor (the record 46) waits.
            bool classroom = OS.GetCmdlineUserArgs().Contains("--classroom");
            // --spellbomb: the party leaves the Magic School after Mr. McGregor's briefing. It walks out of the
            // classroom (the slot's record 26, a touch area at (304,-32,112)) into the corridor (field 782), back
            // through the hall (field 780) to the street (field 771) and into the tunnel (the record 1, at
            // (928,-192,512)), where Lilka catches up with the party and gives Ashley her Spell Bomb; the
            // tunnel's other door (the record 31, at (160,-288,80)) leads to the world map.
            bool spellbomb = OS.GetCmdlineUserArgs().Contains("--spellbomb");
            // --gatebridge: the Gate Bridge on the world map. The party stands at the gate (the map's record 39, the
            // east gate at (13584,-48,5184)) and faces it (the west); the gate refuses, for the bridge is locked
            // ("Opening the Gate Bridge is forbidden. / Sielje Region."). McGregor's Bridge Key (the item 371) is
            // then used on the gate, as a player uses it from the field menu: the gate's program starts with the flag
            // the item use sets (962) and var[11] = the key, and the gate opens ("Opening the Gate Bridge / is
            // permitted.", the flag 396). The party then crosses: the gate's program takes it into the bridge (slot
            // 36, field 482).
            bool gatebridge = OS.GetCmdlineUserArgs().Contains("--gatebridge");
            // --bridge: the Gate Bridge itself. The gate opens with McGregor's Bridge Key and the party crosses
            // the bridge (slot 36): it walks the chain of rooms from the east gate house (the field 482) over the
            // deck and the landings between to the west gate house (the field 494), which opens onto the world map
            // at the west gate (the map's record 38, at (12112,-48,5184)).
            bool bridge = OS.GetCmdlineUserArgs().Contains("--bridge");
            if (school || classroom || spellbomb) host.World.Flags[533] = 1;
            bool doctor = OS.GetCmdlineUserArgs().Contains("--doctor");
            if (doctor)
                host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 12), 118);
            // --travel: the travel to the next chapter. The party is on the world map after the
            // squad's mission; it talks to the place beside it (record 8), whose program sets the
            // travel's flag (1892) and enters the chapter's slot, which the story's flags choose
            // (flag 445 names slot 7). The slot's own field program is the chapter's dispatcher.
            bool travel = OS.GetCmdlineUserArgs().Contains("--travel");
            // --main-game: the run goes on past the prologues into the story after them (slot 94), which is what the
            // three endings' scripts hand over to once flags 1002 to 1004 are all set.
            bool mainGame = OS.GetCmdlineUserArgs().Contains("--main-game");
            // --chapter: the chapter's opening. The cutscene slot (114) sets flag 1102 and hands over to the
            // town of Meria (slot 4's field 210), whose own field program plays the chapter's opening scene.
            bool chapter = OS.GetCmdlineUserArgs().Contains("--chapter");
            // The main game's opening route is installed when a chain hands over to the main game.
            bool mainRoute = false;
            host.PadOverride = FieldPad.None;
            // --warp=field:x:y:z: once the player first has control in the start slot, the leader is moved to that
            // field and place (the story's own way there is not walked).
            var warp = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--warp=", StringComparison.Ordinal))?["--warp=".Length..].Split(':').Select(int.Parse).ToArray();
            (int X, int Z)? walk = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--walk=", StringComparison.Ordinal)) is { } w
                ? (int.Parse(w["--walk=".Length..].Split(':')[0]), int.Parse(w.Split(':')[1])) : null;
            string? capture = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--capture=", StringComparison.Ordinal))?["--capture=".Length..];
            bool through = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--through", StringComparison.Ordinal));
            long throughFrames = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--through=", StringComparison.Ordinal)) is { } throughArg ? long.Parse(throughArg["--through=".Length..]) : mainGame ? 60000 : 20000;
            string? mapWalkSpec = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--map-walk=", StringComparison.Ordinal))?["--map-walk=".Length..];
            if (mapWalkSpec == "brad-tbok") mapWalkSpec = BradMapWalk;
            string[]? mapWalk = mapWalkSpec?.Split(',');
            int mapWalkAt = 0, mapPressed = 0, mapField = -1;
            // The plan over the room's ground to the point a walk step names, the waypoint it follows and the
            // stall the follower keeps count of.
            List<(int X, int Z)>? mapPath = null;
            int mapPathAt = 0, mapPathField = -2;
            long mapPlannedAt = -1;
            (int X, int Z)? mapGoal = null;
            int mapReachedAt = -1, mapStallX = 0, mapStallZ = 0, mapStalled = 0;
            // Where the leader came into the room: the door behind it is the one nearest that point.
            int mapEntryX = 0, mapEntryZ = 0;
            // The room a door step started in: the step ends when the door has been used.
            int mapRoom = -1;
            // The frame a talk step began pressing Cross at.
            long mapTalkFrom = -1;
            long throughFrom = -1; bool throughControl = false; int throughSlot = -2, throughField = -2;
            // A stall detector for the through machinery: the last frame the run changed anything it reports (a slot,
            // a field, control, a message or a task), so a run that stops progressing dumps its flow state instead of
            // spinning to the frame limit.
            long throughSeenAt = -1; int throughSeenSlot = -2, throughSeenField = -2; bool throughSeenControl = false; object? throughSeenMessage = null; int throughSeenTasks = -1; int throughSeenState = 0; int throughSeenCursor = -2; int throughSeenStatus = -2; int throughSeenPage = -2; int throughSeenEase = -2; uint throughSeenBits = 0; int throughSeenSeq = 0; int throughSeenPageFrame = -2; int throughSeenPath = -2; int throughSeenStepRun = 0; int throughSeenLeader = 0; long throughSeenTick = -1;
            // A main-game run plays its prologue and goes on into the story after it: the through machinery (the
            // message windows confirmed, each slot reported) is on from the start, as the prologue's own scripts
            // carry the story on.
            if (mainGame) { through = true; throughFrom = 0; }
            bool defeatCaptured = false;
            int menuUses = 0;
            bool menuCaptured = false, shopCaptured = false, shopBought = false;
            long enteredAt = -1;
            int choiceWanted = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--choice=", StringComparison.Ordinal)) is { } choiceArgument ? int.Parse(choiceArgument["--choice=".Length..]) : -1;
            int tracedField = -1;
            // The option a choice or menu window was picked with.
            int choiceTaken = -1;
            // The menu the lift asked with and what the man on the floor said, as they were on the screen.
            string? liftMenu = null, liftSaid = null;
            object? lastLiftMessage = null;
            bool liftTalked = false;
            bool armBought = false, armCaptured = false;
            int talkRecord = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--talk-record=", StringComparison.Ordinal)) is { } tr ? int.Parse(tr["--talk-record=".Length..]) : -1;
            bool menuTour = OS.GetCmdlineUserArgs().Contains("--menu-tour"), toured = false;
            // --overview: MotionView off, so battles keep the formation's overview camera.
            bool overview = OS.GetCmdlineUserArgs().Contains("--overview");
            bool menuLoad = OS.GetCmdlineUserArgs().Contains("--menu-load");
            int loadStep = 0; long loadedAt = 0;
            bool skinsDumped = false;
            // --auto=n: Auto Battle on with style n (1 attack, 2 original powers) for every character.
            int autoStyle = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--auto=", StringComparison.Ordinal)) is { } autoArg ? int.Parse(autoArg["--auto=".Length..]) : 0;
            bool autoSet = false;
            bool captured = false, capturedFrame = false, spellWindowCaptured = false, spellCastCaptured = false, motionSheetDone = false;
            bool fightListChecked = false, fightListCaptured = false, fightListUp = false;
            int fightListRises = 0;
            // The pictures of the town of Meria's opening, each taken once (the main game's own slot 3).
            HashSet<string> meriaShots = new();
            bool campShot = false;
            int campStill = 0, campPitch = -1, campYaw = -1, campDistance = -1;
            // --capture-every=N: in --through, a capture every N frames (600 by default).
            int captureEvery = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--capture-every=", StringComparison.Ordinal)) is { } ce ? int.Parse(ce["--capture-every=".Length..]) : 600;
            int[]? cameraSweep = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--camera-sweep=", StringComparison.Ordinal)) is { } sw ? sw["--camera-sweep=".Length..].Split(':').Select(int.Parse).ToArray() : null;
            long? captureFrame = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--capture-frame=", StringComparison.Ordinal)) is { } cf ? long.Parse(cf["--capture-frame=".Length..]) : null;
            // --capture-frames=a,b,c: a picture at each of the frames, with the camera and the actors it sees.
            HashSet<long> captureFrames = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--capture-frames=", StringComparison.Ordinal)) is { } cfs
                ? cfs["--capture-frames=".Length..].Split(',').Select(long.Parse).ToHashSet() : [];
            HashSet<long> capturedFrames = [];
            HashSet<long>? truckShots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--truck-shots=", StringComparison.Ordinal)) is { } ts
                ? ts["--truck-shots=".Length..].Split(',').Select(s => long.Parse(s)).ToHashSet() : null;
            // --spell=n: the party's spell list (the world's, 0x80055418) is set to the spell n, so an effect no
            // member knows can be seen (Break is spell 0).
            int spellWanted = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--spell=", StringComparison.Ordinal)) is { } spellNumber
                ? int.Parse(spellNumber["--spell=".Length..]) : -1;
            bool talk = OS.GetCmdlineUserArgs().Contains("--talk"), shoot = OS.GetCmdlineUserArgs().Contains("--shoot"), aimOnly = OS.GetCmdlineUserArgs().Contains("--aim");
            int? lastHit = null;
            int? walkHeight = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--walk=", StringComparison.Ordinal))?.Split(':') is { Length: 3 } three ? int.Parse(three[2]) : null;
            // --route=T2,T8,S66,P1:2,W1:2...: in turn, walk to record n's actor and talk to it (T), or shoot it from where the
            // leader stands (S); a step is done once its talk starts an event or its shot strikes. P x:z plans a way to a
            // point, W x:z walks straight to it, C turns the field camera (in 4096ths of a turn), Z waits for frames.
            string? routeSpec = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--route=", StringComparison.Ordinal))?["--route=".Length..];
            // The route's own name says which story it is, so the flags are read before the name is replaced.
            bool inn = routeSpec?.StartsWith("inn", StringComparison.Ordinal) == true;
            if (routeSpec?.StartsWith("lilka-puzzle", StringComparison.Ordinal) == true) routeSpec = LilkaPuzzleRoute + routeSpec["lilka-puzzle".Length..];
            if (routeSpec?.StartsWith("ashley-ruins", StringComparison.Ordinal) == true) routeSpec = AshleyRuinsRoute + routeSpec["ashley-ruins".Length..];
            if (routeSpec?.StartsWith("brad-forest", StringComparison.Ordinal) == true) routeSpec = BradForestRoute + routeSpec["brad-forest".Length..];
            if (routeSpec?.StartsWith("main", StringComparison.Ordinal) == true) routeSpec = MainGameOpeningRoute + routeSpec["main".Length..];
            if (inn && routeSpec is { } innSpec) routeSpec = MainGameInnRoute + innSpec["inn".Length..];
            bool cathedral = routeSpec?.StartsWith("cathedral", StringComparison.Ordinal) == true;
            if (cathedral) routeSpec = CathedralRoute + routeSpec!["cathedral".Length..];
            bool favour = routeSpec?.StartsWith("favour", StringComparison.Ordinal) == true;
            // The inn's route (the naming of the innkeeper's daughter) warps the leader into the inn's upstairs,
            // where the innkeeper stands, so the naming can be reached.
            if (inn) warp = [207, InnkeeperX, -32, InnkeeperZ];
            if (favour) routeSpec = FavourRoute + routeSpec!["favour".Length..];
            bool crest = routeSpec?.StartsWith("crest-sorceress", StringComparison.Ordinal) == true;
            if (crest) routeSpec = CrestSorceressRoute + routeSpec!["crest-sorceress".Length..];
            bool chapterRoom = routeSpec?.StartsWith("chapter-room", StringComparison.Ordinal) == true;
            if (chapterRoom) routeSpec = ChapterRoomRoute + routeSpec!["chapter-room".Length..];
            bool lift = routeSpec?.StartsWith("lift", StringComparison.Ordinal) == true;
            if (lift) routeSpec = LiftRoute + routeSpec!["lift".Length..];
            bool village = routeSpec?.StartsWith("village", StringComparison.Ordinal) == true;
            if (village) routeSpec = VillageRoute + routeSpec!["village".Length..];
            // The lift's check takes a floor of its own (the second), so that the pick is proved to reach the
            // script: a bare Cross would take the first option and go to the third floor.
            if (lift && choiceWanted < 0) choiceWanted = 1;
            static List<(char Kind, int Record)> ParseRoute(string spec) => spec
                .Split(',').Select(step => step[0] is 'P' or 'W'
                    ? (Kind: step[0], Record: int.Parse(step[1..].Split(':')[0]) * 65536 + int.Parse(step.Split(':')[1]))
                    : (Kind: step[0], Record: int.Parse(step[1..]))).ToList();
            var route = routeSpec == null ? null : ParseRoute(routeSpec);

            // --chain=brad,lilka: the prologues played in one game, as a player plays them: after each ending's CHARACTER
            // SELECT the next character of the list is chosen and its named route played; once the last ending enters
            // slot 94 (the story after the prologues) the check ends.
            var chain = new Queue<Protagonist>((OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--chain=", StringComparison.Ordinal))?["--chain=".Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries) ?? []).Select(name => Enum.Parse<Protagonist>(name, ignoreCase: true)));
            bool chained = chain.Count > 0;
            // The main game's own entry: a prologue's ending tests the three started flags (1002 to 1004) and, when
            // all three are set, enters slot 94 instead of asking for CHARACTER SELECT. A main-game run therefore
            // plays a prologue with the other two counted as played. A chain is left alone: it plays each prologue
            // through CHARACTER SELECT, and the game sets the flags as it goes.
            if (mainGame && !chained)
                for (int flag = Wol.Games.Wild2.Title.PrologueStart.StartedFlag;
                    flag < Wol.Games.Wild2.Title.PrologueStart.StartedFlag + 3; flag++) host.World.Flags[flag] = 1;
            // A chain plays each prologue to its ending, as a player plays them: the route walks the prologue and
            // the run goes on into the ending (the through machinery), where the CHARACTER SELECT picks the next.
            if (chained) through = true;
            // The run begins in the first character's prologue, so that one's place in the chain is already done: the
            // chain names the characters the prologues after it are played in.
            if (chained && chain.Peek() == character) chain.Dequeue();
            Protagonist? chosenNext = null;
            long frameLimit = mainGame ? FrameLimit * 12 : chained ? FrameLimit * 4 : FrameLimit;
            int routeAt = 0, battlesAtRouteEnd = -1, reachedAt = -1, cameraYaw = -1;
            long struckAt = -1, waitFrom = -1;
            int hitsAtStep = 0, stepField = -1;
            bool precise = false, lining = false;
            int stallX = 0, stallZ = 0, stalled = 0;
            bool lostAfterStrike = false;
            // --boss: after the route, keep going (no input) until a battle has been won.
            bool commandChecked = false, runCaptured = false;
            int effectsSeen = 0;
            var effectCaptured = new HashSet<int>();
            string? lastBanner = null;
            int forces = 0;
            bool awaitBoss = OS.GetCmdlineUserArgs().Contains("--boss"), trace = OS.GetCmdlineUserArgs().Contains("--trace");
            bool traceCamera = OS.GetCmdlineUserArgs().Contains("--trace-camera");
            int meriaLastFocus = -1, meriaLastFocusY = -1;
            int meriaFrames = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--meria-frames=", StringComparison.Ordinal)) is { } mf ? int.Parse(mf["--meria-frames=".Length..]) : 0;
            int meriaFrom = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--meria-from=", StringComparison.Ordinal)) is { } mo ? int.Parse(mo["--meria-from=".Length..]) : 0;
            int campFrames = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--camp-frames=", StringComparison.Ordinal)) is { } cfr ? int.Parse(cfr["--camp-frames=".Length..]) : 0;
            List<(int X, int Z)>? path = null;
            int pathAt = 0;
            long awaiting = -1, naming = -1;
            object? lastSaid = null; int chapterSaid = 0, missionSaid = 0, irvingSaid = 0, stowSaid = 0, filgaiaSaid = 0;
            // The arrival's own end has been checked (the village), so the route that goes on from it can be.
            bool arrivalDone = false;
            // The party is on the headquarters' third floor, and the enemy attack on the village has played.
            bool onThirdFloor = false, attacked = false, attackSceneDone = false, catapultDone = false, escapeDone = false, villageArrivalDone = false, pillarEntered = false, pillarDone = false, summitDone = false, galadSeen = false, aircraftDone = false, duelPlaced = false, duelDone = false, flightPlaced = false, flightDone = false, kingDone = false, tabletsDone = false, roadWarped = false, roadDone = false, peddlerPlaced = false, peddlerDone = false, damzenPlaced = false, damzenDone = false, doctorTalked = false, doctorPlaced = false, doctorDone = false, schoolPlaced = false, schoolDoor = false, schoolDone = false, classroomHall = false, classroomTalked = false, classroomLilka = false, classroomDone = false, spellbombClassroom = false, spellbombCorridor = false, spellbombHall = false, spellbombStreet = false, spellbombTunnel = false, spellbombLilka = false, spellbombDone = false;
            bool gatebridgePlaced = false, gatebridgeTurned = false, gatebridgeRefused = false, gatebridgeOpened = false, gatebridgeDone = false;
            int gatebridgeTurning = 0;
            // The bridge's own state: whether the party is on it, the room it is in now and the rooms it has been in.
            bool bridgeEntered = false, bridgeDone = false;
            int bridgeRoom = 0;
            var bridgeRooms = new List<int>();
            // The lines the run shows, as they open, for the checks that read them, and the counters of
            // the scenes the checks look for: both the run's own path and the through machinery's count a line
            // once.
            List<string> saidLines = []; object? lastSaidLine = null;
            void CountMessage(Wol.Games.Wild2.Events.FieldMessage message)
            {
                if (ReferenceEquals(message, lastSaidLine)) return;
                lastSaidLine = message;
                saidLines.Add(FieldControlContracts.Plain(message));
                if (host.Slot?.Index == 4 && scene.Room.Room?.Index == 210) { chapterSaid++; missionSaid++; }
                else if (host.Slot?.Index == 63 && scene.Room.Room?.Index == 564) irvingSaid++;
                else if (host.Slot?.Index == 63 && scene.Room.Room?.Index == 553) stowSaid++;
                else if (host.Slot?.Index == 7 && scene.Room.Room?.Index == 550) filgaiaSaid++;
            }
            bool chapterShop = false;
            int battles = 0, slotsAtBattle = 0;
            var slots = new List<int> { start.Slot };
            // The Fight command's list holds the executable's commands in its order; the bot puts the cursor on one of
            // them by the distance the cursor has to travel along the list.
            // How well a spell's elements meet a fighter's affinities: 2 for one it is weak to, 0 for one it halves,
            // nullifies or absorbs, 1 otherwise.
            static int Edge(Wol.Games.Wild2.Scenes.Battle.BattleScreen shown, BattleSpell spell, Combatant foe)
            {
                int elements = shown.State.Actions[spell.Action].Elements;
                if ((elements & foe.Elements.Weak) != 0) return 2;
                return (elements & (foe.Elements.Halved | foe.Elements.Nullified | foe.Elements.Absorbed)) != 0 ? 0 : 1;
            }
            static void MoveTo(Wol.Games.Wild2.Scenes.Battle.BattleScreen shown, Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice choice)
            {
                var list = shown.FightCommands;
                if (shown.FightCursor is not { } at || list.IndexOf(choice) < 0) return;
                shown.Move(list.IndexOf(choice) - list.IndexOf(at));
            }
            for (long i = 0; i < frameLimit; i++)
            {
                if (scene.Battle is { } shown)
                {
                    // The battle's opening (the band the picture comes in as) is skipped: these checks
                    // are about the commands and the fight, not the transition that stands before them.
                    shown.SkipOpening();
                    BattleOutcome? outcome = null;
                    shown.Finished += result => outcome = result;
                    var state = shown.State;
                    int rounds = 0, heals = 0, casts = 0;
                    var member0Spells = state.Party.SelectMany(m => m.Spells).Select(spell => spell.Name).ToHashSet();
                    bool openingCaptured = capture == null;
                    // --hp=n: every party member starts the battle with n HP (a check of the defeat screen and Continue).
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--hp=", StringComparison.Ordinal)) is { } hpArg)
                        foreach (var member in state.Party) member.Record.Hp = int.Parse(hpArg["--hp=".Length..]);
                    // --fp=n: every party member starts the battle with n FP in tenths (a spell the member cannot
                    // afford is never cast).
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--fp=", StringComparison.Ordinal)) is { } fpArg)
                        foreach (var member in state.Party) member.Record.Fp = int.Parse(fpArg["--fp=".Length..]);
                    if (spellWanted >= 0)
                        GD.Print($"BOSS_SPELL: the party's spell list is set to {spellWanted} ({string.Join(", ", state.Party.Select(m => string.Join("/", m.Spells.Select(s => s.Name))))})");
                    if (autoStyle > 0) GD.Print($"BOSS_AUTO: battle {battles + 1} begins with Auto {(state.Auto ? "on" : "off")}; party {string.Join(", ", state.Party.Select(m => $"{m.Name} spells [{string.Join("/", m.Spells.Select(s => s.Name + ":" + s.Action))}] arms [{string.Join("/", m.Arms.Select(a => a.Name + ":" + a.Bullets))}]"))}");
                    for (int frame = 0; frame < 60 * 1800 && outcome == null; frame++)
                    {
                        if (autoStyle > 0 && shown.AwaitingCommand) { GD.Print($"BOSS_AUTO_FAILED: {shown.Commander?.Name} was asked for a command"); autoStyle = 0; }
                        // BattleCommand Neutral (the default): an icon only while its direction is held, the centre again
                        // on the release; the Auto command turns the game's Auto Battle byte on and off.
                        if (!commandChecked && shown.ChoosingCommand && !shown.FixedCommand)
                        {
                            commandChecked = true;
                            shown._UnhandledInput(new InputEventAction { Action = "ps_right", Pressed = true });
                            bool held = shown.Window.Selected == Wol.Games.Wild2.Scenes.Battle.BattleWindow.FleeIcon;
                            shown._UnhandledInput(new InputEventAction { Action = "ps_right", Pressed = false });
                            bool back = shown.Window.Selected == Wol.Games.Wild2.Scenes.Battle.BattleWindow.FightIcon;
                            GD.Print($"BOSS_COMMAND: BattleCommand Neutral: right held {held}, released {back}");
                            if (!held || !back) throw new InvalidOperationException("BattleCommand Neutral does not hold Flee only while right is held");
                            foreach (var (action, icon) in new (string, int)[]
                            {
                                ("ps_left", Wol.Games.Wild2.Scenes.Battle.BattleWindow.AutoIcon),
                                ("ps_up", Wol.Games.Wild2.Scenes.Battle.BattleWindow.EquipIcon),
                                ("ps_down", Wol.Games.Wild2.Scenes.Battle.BattleWindow.FormIcon),
                            })
                            {
                                shown._UnhandledInput(new InputEventAction { Action = action, Pressed = true });
                                bool on = shown.Window.Selected == icon;
                                shown._UnhandledInput(new InputEventAction { Action = action, Pressed = false });
                                if (!on || shown.Window.Selected != Wol.Games.Wild2.Scenes.Battle.BattleWindow.FightIcon)
                                    throw new InvalidOperationException($"BattleCommand Neutral does not hold {action} on its icon only while it is held");
                            }
                            GD.Print("BOSS_COMMAND: the cross holds Auto, Equip and Form while their direction is held");
                            // The Auto command: the game's Auto Battle byte (G+0x9B6) turns on and off. A member with an
                            // automatic style would act by it, so the check waits for one without.
                            if (shown.Commander?.Record.AutoStyle == 0)
                            {
                                shown._UnhandledInput(new InputEventAction { Action = "ps_left", Pressed = true });
                                shown._UnhandledInput(new InputEventAction { Action = "ps_cross", Pressed = true });
                                bool on = shown.State.Auto;
                                shown._UnhandledInput(new InputEventAction { Action = "ps_left", Pressed = false });
                                shown._UnhandledInput(new InputEventAction { Action = "ps_left", Pressed = true });
                                shown._UnhandledInput(new InputEventAction { Action = "ps_cross", Pressed = true });
                                bool off = !shown.State.Auto;
                                shown._UnhandledInput(new InputEventAction { Action = "ps_left", Pressed = false });
                                GD.Print($"BOSS_COMMAND: the Auto command turns Auto Battle on {on} and off again {off}");
                                if (!on || !off) throw new InvalidOperationException("the Auto command does not turn Auto Battle on and off");
                            }
                        }
                        // --capture: the Fight command's list as it opens, at the panel's second opening: the
                        // footage holds it after the enemy's first action (longplay 1457.5 s, where Ashley stands at 62 of
                        // 100 HP after the claw), so our picture is taken at that moment too.
                        if (shown.FightCursor == null) fightListUp = false;
                        else if (!fightListUp) { fightListUp = true; fightListRises++; }
                        if (capture != null && !fightListCaptured && fightListRises >= 2 && shown.FightCursor != null)
                        {
                            // The footage holds the command cross with the arena in the overview (the camera has come
                            // to where it heads, the retail's flag 0x23), so the picture waits for the camera to arrive.
                            for (int settle = 0; settle < 60 && !shown.CameraArrived; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            fightListCaptured = true;
                            var picture = shown.GetViewport().GetTexture().GetImage();
                            if (shown.GetViewport().UseHdr2D)
                            {
                                picture.Convert(Image.Format.Rgbaf);
                                for (int y = 0; y < picture.GetHeight(); y++)
                                    for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                            }
                            picture.Convert(Image.Format.Rgba8);
                            System.IO.Directory.CreateDirectory(capture);
                            string file = System.IO.Path.Combine(capture, "battle_fight_list.png");
                            picture.SavePng(file);
                            GD.Print($"BOSS_CAPTURE: {file}");
                        }
                        if (shown.AwaitingCommand)
                        {
                            // The Fight command's list: the executable's commands in its order (the plain names at
                            // 0x8001E2D5 on) and the help line for the one under the cursor (the legends at 0x8001E1F4 on).
                            if (!fightListChecked && shown.FightCursor != null)
                            {
                                fightListChecked = true;
                                // The commands are chosen on the command cross, so the list is the screen's own: the
                                // executable's commands in its order (the plain names at 0x8001E2D5 on) and the help
                                // line of the one under the cursor (the legends at 0x8001E1F4 on).
                                var lines = shown.FightCommandLines;
                                string[] names = lines.Select(line => line.Name).ToArray();
                                int at = shown.FightCursor is { } cursor ? shown.FightCommands.IndexOf(cursor) : -1;
                                string help = at >= 0 && at < lines.Count ? lines[at].Help : "";
                                GD.Print($"BOSS_FIGHT_LIST: {string.Join(", ", names)}; help {help}");
                                if (!names.SequenceEqual(new[] { "Attack", "Items", "Original Powers", "Custom Command", "Defend" }))
                                    throw new InvalidOperationException($"the Fight list does not hold the executable's commands ({string.Join(", ", names)})");
                                if (!help.Contains("Attack with normal weapon"))
                                    throw new InvalidOperationException("the help line does not name the command under the cursor");
                            }
                            // A player's plain plan: Fight; heal with the first usable item (the Heal Berry) when the
                            // member's HP is under 60 %, otherwise attack the first enemy: a member at 40 % of its HP
                            // is one hit from the end, and the fight is lost before the next one.
                            var member = shown.Commander;
                            // Hurt and able to heal: disease (status 8) keeps HP from healing, so a diseased member fights on.
                            bool hurt = member != null && member.Record.Hp * 10 < member.Record.MaxHp * 6 && (member.Record.Status & 8) == 0;
                            // A member with spells: Heal when hurt and otherwise the spell that meets the enemy's affinities
                            // best (the one it is weak to first, as the footage's Freeze on a Gohm), while the FP lasts.
                            var foe = shown.State.Enemies.FirstOrDefault(e => e.Alive);
                            BattleSpell? wanted = member?.Spells.Where(spell => (hurt ? spell.Name == "Heal" : spell.OnEnemy) && BattleState.CanCast(member, spell))
                                .OrderByDescending(spell => hurt || foe == null ? 0 : Edge(shown, spell, foe))
                                .Select(spell => (BattleSpell?)spell).FirstOrDefault();
                            bool low = hurt && shown.State.UsableItems.Any();
                            // A member with ARMs shoots one with bullets left at a strong enemy (100 HP or more): the
                            // Spawns halve the weapon's damage, and the gun answers them.
                            var armWanted = !hurt && member != null && shown.State.Enemies.Any(e => e.Alive && e.Record.MaxHp >= 100)
                                ? member.Arms.FirstOrDefault(arm => arm.Bullets > 0) : null;
                            if (trace && frame % 30 == 0) GD.Print($"BOSS_BOT: frame {frame} member {member?.Name} spells {member?.Spells.Count} fp {member?.Record.Fp} wanted {wanted?.Name} cursor {shown.FightCursor} spell {shown.SpellCursor?.Name} choosing {shown.ChoosingSpell}");
                            // Brad's Lock On before an ARM shot when his FP allows (Fight, up to Custom Command, the first ability).
                            bool lockOn = armWanted != null && member?.Character == 1 && shown.State.CanForce(member, 0);
                            // A confirm the member cannot afford plays a sound and leaves Phase.Force unchanged
                            // (BattleScreen.cs:1335), so confirming blindly loops here; step to the next ability instead.
                            if (shown.ChoosingForce)
                            {
                                if (member != null && shown.State.CanForce(member, shown.ForceCursor)) { forces++; shown.Confirm(); }
                                // No ability the member can pay for: leave Force rather than circling the cursor.
                                else if (member == null || !Enumerable.Range(0, BattleState.ForceAbilities).Any(slot => shown.State.CanForce(member, slot))) shown.Back();
                                else shown.Move(1);
                            }
                            else if (lockOn && !shown.ChoosingSpell && shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Attack)
                                MoveTo(shown, Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Force);
                            else if (lockOn && !shown.ChoosingSpell && shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Force) shown.Confirm();
                            else if (shown.ChoosingSpell && member?.Arms.Count > 0)
                            {
                                if (armWanted == null) shown.Back();
                                else if (!ReferenceEquals(shown.ArmCursor, armWanted)) shown.Move(1);
                                else { casts++; shown.Confirm(); }
                            }
                            else if (shown.ChoosingSpell)
                            {
                                if (wanted == null) shown.Back();
                                else if (shown.SpellCursor?.Number != wanted.Value.Number) shown.Move(1);
                                else { casts++; shown.Confirm(); }
                            }
                            else if (shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Attack && (wanted != null || armWanted != null)) shown.Move(2);
                            else if (shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Powers && wanted == null && armWanted == null) shown.Move(-2);
                            else if (shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Attack && low) { MoveTo(shown, Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Items); heals++; }
                            else { if (shown.FightCursor == Wol.Games.Wild2.Scenes.Battle.BattleScreen.FightChoice.Attack) rounds++; shown.Confirm(); }
                        }
                        else if (shown.AwaitingResult) shown.Confirm();
                        // The defeat screen: Continue (the cursor starts on it) while a Gimel Coin is left.
                        else if (shown.AwaitingDefeat && frame % 30 == 29)
                        {
                            // --capture: the defeat screen as it first shows.
                            if (capture != null && !defeatCaptured)
                            {
                                defeatCaptured = true;
                                var picture = shown.GetViewport().GetTexture().GetImage();
                                if (shown.GetViewport().UseHdr2D)
                                {
                                    picture.Convert(Image.Format.Rgbaf);
                                    for (int y = 0; y < picture.GetHeight(); y++)
                                        for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                                }
                                picture.Convert(Image.Format.Rgba8);
                                System.IO.Directory.CreateDirectory(capture);
                                picture.SavePng(System.IO.Path.Combine(capture, "battle_defeat.png"));
                            }
                            shown.Confirm();
                        }
                        // --motion-sheet: in the first battle, every motion part of the first member and the first enemy in
                        // turn, three moments each, saved for identifying them against the footage (a reading aid).
                        if (capture != null && battles == 0 && shown.AwaitingCommand && OS.GetCmdlineUserArgs().Contains("--motion-sheet") && !motionSheetDone)
                        {
                            motionSheetDone = true;
                            foreach (var fighter in new[] { state.Party[0], state.Enemies[0] })
                                for (int part = 1; part < 32; part++)
                                {
                                    var stream = content.Battle.Part(BattleUnit.Entry(fighter.Unit), part);
                                    if (stream.Length <= BattleMotion.HeaderSize || stream[BattleMotion.HeaderSize + 1] != 0x48) continue;
                                    int keys = BattleMotion.Decode(stream).Keys;
                                    shown.PlayMotion(fighter, part, -1, holds: true);
                                    for (int moment = 0; moment < 3; moment++)
                                    {
                                        for (int frame2 = 0; frame2 < (moment == 0 ? 3 : keys); frame2++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                        var picture = shown.GetViewport().GetTexture().GetImage();
                                        picture.Convert(Image.Format.Rgba8);
                                        System.IO.Directory.CreateDirectory(capture);
                                        picture.SavePng(System.IO.Path.Combine(capture, $"motion_{fighter.Name}_p{part:00}_{moment}.png"));
                                    }
                                }
                            shown.PlayMotion(state.Party[0], 1, -1);
                            shown.PlayMotion(state.Enemies[0], 1, -1);
                            GD.Print("BOSS_MOTION_SHEET: done");
                        }
                        // --capture: each battle's opening, at its first command.
                        if (!openingCaptured && shown.AwaitingCommand)
                        {
                            openingCaptured = true;
                            for (int settle = 0; settle < 20; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            var opening = shown.GetViewport().GetTexture().GetImage();
                            if (shown.GetViewport().UseHdr2D)
                            {
                                opening.Convert(Image.Format.Rgbaf);
                                for (int y = 0; y < opening.GetHeight(); y++)
                                    for (int x = 0; x < opening.GetWidth(); x++) opening.SetPixel(x, y, opening.GetPixel(x, y).LinearToSrgb());
                            }
                            opening.Convert(Image.Format.Rgba8);
                            System.IO.Directory.CreateDirectory(capture!);
                            opening.SavePng(System.IO.Path.Combine(capture!, $"battle_{battles + 1}_{state.Enemies[0].Name}.png"));
                        }
                        // --capture: each action's name banner as it first shows (battle_banner_NAME.png). The banner
                        // stands while the camera moves to the action's shot, so this is the picture of the action's
                        // presentation over the arena.
                        if (capture != null && shown.Overlay.MessageText is { Length: > 0 } banner && banner != lastBanner)
                        {
                            lastBanner = banner;
                            string name = new string(banner.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
                            string file = System.IO.Path.Combine(capture, $"battle_banner_{name}.png");
                            // The first time each banner stands is kept: the later ones are the same action again, over a
                            // fight that has gone on.
                            if (!System.IO.File.Exists(file))
                            {
                                // The footage's banner stands for two seconds while the camera swings about the
                                // actor: at 1452.4 s he is close and standing, and by 1453.0 s the camera has
                                // pulled back. The picture to take is the banner's own first moment, and the
                                // frames that follow are kept beside it, so the footage's moment can be found
                                // among them.
                                System.IO.Directory.CreateDirectory(capture);
                                for (int settle = 0; settle < 40; settle++)
                                {
                                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                    var bannerFrame = shown.GetViewport().GetTexture().GetImage();
                                    if (shown.GetViewport().UseHdr2D)
                                    {
                                        bannerFrame.Convert(Image.Format.Rgbaf);
                                        for (int y = 0; y < bannerFrame.GetHeight(); y++)
                                            for (int x = 0; x < bannerFrame.GetWidth(); x++) bannerFrame.SetPixel(x, y, bannerFrame.GetPixel(x, y).LinearToSrgb());
                                    }
                                    bannerFrame.Convert(Image.Format.Rgba8);
                                    bannerFrame.SavePng(settle == 0 ? file : System.IO.Path.Combine(capture, $"{System.IO.Path.GetFileNameWithoutExtension(file)}_f{settle:00}.png"));
                                    if (settle == 0) GD.Print($"BOSS_CAPTURE: {file}");
                                }
                            }
                        }
                        // --capture: each effect number the first time it starts (battle_effect_N.png), a few frames in.
                        // The frames are the effect's own first ones, where the footage holds a hit's burst: the claw's
                        // red flash is at 1453.6 s of the longplay, one or two frames after Kalivos's arm lands, and by
                        // the twelfth frame the ring has grown four times over and faded, so the picture taken then is a
                        // moment the footage does not hold.
                        if (capture != null && shown.EffectsStarted != effectsSeen)
                        {
                            effectsSeen = shown.EffectsStarted;
                            int number = shown.LastEffect;
                            if (effectCaptured.Add(number))
                            {
                                // The footage's own picture of the claw's strike is the arm sweeping in, with the
                                // camera still coming to the shot: the reference longplay holds the Kalivos close
                                // on the right of the picture and Ashley small on the left at 1451.9 s, and the
                                // flash itself only at 1455.45 s, three seconds later, on the claw's second
                                // strike. The picture to take is therefore the effect's own first frame, and the
                                // frames that follow are kept so the footage's own moment can be found among them.
                                var first = shown.GetViewport().GetTexture().GetImage();
                                if (shown.GetViewport().UseHdr2D)
                                {
                                    first.Convert(Image.Format.Rgbaf);
                                    for (int y = 0; y < first.GetHeight(); y++)
                                        for (int x = 0; x < first.GetWidth(); x++) first.SetPixel(x, y, first.GetPixel(x, y).LinearToSrgb());
                                }
                                first.Convert(Image.Format.Rgba8);
                                first.SavePng(System.IO.Path.Combine(capture, $"battle_effect_{number}.png"));

                                // The frames that follow: the retail's flash lands at the end of the camera's move
                                // in, and the effect's own frames run on after it.
                                for (int step = 1; step <= 12; step++)
                                {
                                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                    var shotFrame = shown.GetViewport().GetTexture().GetImage();
                                    shotFrame.Convert(Image.Format.Rgba8);
                                    shotFrame.SavePng(System.IO.Path.Combine(capture, $"battle_effect_{number}_f{step:00}.png"));
                                }
                                // And the shot the camera comes to (the retail's flag 0x23, the camera's own
                                // arrival), which is the picture the footage holds when the flash is at its height.
                                for (int settle = 0; settle < 60 && !shown.CameraArrived; settle++)
                                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                var hit = shown.GetViewport().GetTexture().GetImage();
                                if (shown.GetViewport().UseHdr2D)
                                {
                                    hit.Convert(Image.Format.Rgbaf);
                                    for (int y = 0; y < hit.GetHeight(); y++)
                                        for (int x = 0; x < hit.GetWidth(); x++) hit.SetPixel(x, y, hit.GetPixel(x, y).LinearToSrgb());
                                }
                                hit.Convert(Image.Format.Rgba8);
                                hit.SavePng(System.IO.Path.Combine(capture, $"battle_effect_{number}_shot.png"));
                                // And again a little later, where the effect's own pieces are in the air.
                                for (int settle = 0; settle < 24; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                var late = shown.GetViewport().GetTexture().GetImage();
                                if (shown.GetViewport().UseHdr2D)
                                {
                                    late.Convert(Image.Format.Rgbaf);
                                    for (int y = 0; y < late.GetHeight(); y++)
                                        for (int x = 0; x < late.GetWidth(); x++) late.SetPixel(x, y, late.GetPixel(x, y).LinearToSrgb());
                                }
                                late.Convert(Image.Format.Rgba8);
                                late.SavePng(System.IO.Path.Combine(capture, $"battle_effect_{number}_late.png"));
                            }
                        }
                        // --capture: a fighter's run to its target, mid-way.
                        if (capture != null && !runCaptured && shown.Running)
                        {
                            runCaptured = true;
                            for (int settle = 0; settle < 8; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            var run = shown.GetViewport().GetTexture().GetImage();
                            run.Convert(Image.Format.Rgba8);
                            run.SavePng(System.IO.Path.Combine(capture, "battle_run.png"));
                        }
                        // --capture: the spell window as it opens, and a spell's line and number as they show.
                        if (capture != null && (shown.ChoosingSpell && !spellWindowCaptured || shown.Overlay.MessageText is { } line && member0Spells.Contains(line) && !spellCastCaptured))
                        {
                            bool window = shown.ChoosingSpell;
                            if (window) spellWindowCaptured = true; else spellCastCaptured = true;
                            for (int settle = 0; settle < (window ? 6 : 20); settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            var picture = shown.GetViewport().GetTexture().GetImage();
                            if (shown.GetViewport().UseHdr2D)
                            {
                                picture.Convert(Image.Format.Rgbaf);
                                for (int y = 0; y < picture.GetHeight(); y++)
                                    for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                            }
                            picture.Convert(Image.Format.Rgba8);
                            System.IO.Directory.CreateDirectory(capture);
                            string file = System.IO.Path.Combine(capture, window ? "battle_spell_window.png" : "battle_spell_cast.png");
                            picture.SavePng(file);
                            GD.Print($"BOSS_CAPTURE: {file}; target window {shown.Overlay.TargetName}; message {shown.Overlay.MessageText}");
                            if (spellWindowCaptured && spellCastCaptured && OS.GetCmdlineUserArgs().Contains("--stop-after-capture")) { GetTree().Quit(0); return; }
                        }
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    }
                    battles++;
                    if (state.UnbuiltFormulas.Count > 0) GD.Print($"BOSS_UNBUILT_FORMULAS: {string.Join(",", state.UnbuiltFormulas)}"); GD.Print($"BOSS_BATTLE: {string.Join(", ", state.Enemies.Select(e => $"{e.Name} {e.Letter} (unit {e.Unit}, {e.Record.MaxHp} HP, elements {e.Elements})"))}: {outcome?.ToString() ?? "not over"} after {rounds} attacks, {casts} spells, {forces} force abilities and {heals} heals; "
                        + string.Join(", ", state.Party.Select(m => $"{m.Name} {m.Record.Hp}/{m.Record.MaxHp} HP, level {m.Record.Level + 1}"))
                       + $" [world party {string.Join(',', host.World.PartyMembers.Take(Wol.Games.Wild2.Events.FieldWorld.PartySize).Where(m => m >= 0))}]");
                    if (outcome == BattleOutcome.Continued)
                    {
                        // The field fights the same battle again from the state it began with (FieldScene.EndBattle).
                        GD.Print($"BOSS_CONTINUE: Continue {scene.Continues} chosen; {host.World.ItemCounts[BattleState.GimelCoin]} Gimel Coin(s) left after the retry took them");
                        battles--;
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        continue;
                    }
                    if (outcome != BattleOutcome.Victory) throw new InvalidOperationException($"the battle was not won ({outcome})");
                    slotsAtBattle = slots.Count;
                    continue;
                }
                if (spellWanted >= 0)
                    for (int spell = 0; spell < host.World.Spells.Length; spell++) host.World.Spells[spell] = (byte)spellWanted;
                host.Frame();
                scene.Driver.Advance();
                // --trace: the room the run is in, as it changes (the slot is reported when the slot changes).
                if (trace && scene.Room.Room?.Index != tracedField) { tracedField = scene.Room.Room?.Index ?? -1; GD.Print($"BOSS_FIELD: frame {host.Frames}: slot {host.Slot?.Index}, field {tracedField}"); }
                if (OS.GetCmdlineUserArgs().Contains("--objects"))
                    GD.Print($"BOSS_OBJECTS: frame {host.Frames}: objects {string.Join(" ", scene.Room.Objects.Select(o => $"record {o.Record} model {o.Model} at ({o.X},{o.Y},{o.Z})"))}; actors {string.Join(" ", host.World.Actors.Select(a => $"{a.Id}@({a.Position.X >> 8},{a.Position.Y >> 8},{a.Position.Z >> 8}) rot({a.RotationX},{a.RotationY},{a.RotationZ}) box {a.BoxSizeX}x{a.BoxSizeY}x{a.BoxSizeZ} at {a.BoxOffsetX},{a.BoxOffsetY},{a.BoxOffsetZ}{(a.BoxFromShape ? " shape" : "")}"))}; camera pitch {host.World.Camera.PitchApplied}/{host.World.Camera.PitchTarget} yaw {host.World.Camera.YawApplied}/{host.World.Camera.YawTarget} distance {host.World.Camera.DistanceApplied}/{host.World.Camera.DistanceTarget} focus ({host.World.Camera.FocusApplied.X >> 8},{host.World.Camera.FocusApplied.Y >> 8},{host.World.Camera.FocusApplied.Z >> 8})/{(host.World.Camera.FocusTarget.X >> 8)},{(host.World.Camera.FocusTarget.Y >> 8)},{(host.World.Camera.FocusTarget.Z >> 8)}; draws {host.World.Overlay.Draws.Count}; fade {host.FadeCommand} colour {host.FadeColour}");
                if (host.Slot is { } slot && slots[^1] != slot.Index)
                {
                    slots.Add(slot.Index);
                    GD.Print($"BOSS_SLOT: frame {host.Frames}: slot {slot.Index}, field {scene.Room.Room?.Index}");
                    if (trace) GD.Print($"BOSS_FLAGS: {string.Join(" ", Enumerable.Range(0, 2048).Where(f => host.World.Flags[f] != 0))}; actors {string.Join(" ", host.World.Actors.Select(a => a.Id))}");
                    if (chained && slot.Index == AfterProloguesSlot)
                    {
                        if (!mainGame)
                        {
                            GD.Print($"BOSS_CHAIN_OK: the three prologues played in one game ({battles} battles won); the last ending entered slot {AfterProloguesSlot}, field {scene.Room.Room?.Index}, at frame {host.Frames} (slots {string.Join(" ", slots)})");
                            GetTree().Quit(0);
                            return;
                        }
                        // The main game: the story after the prologues. The run goes on as the --through run does, with
                        // the battle bot and the message windows' own presses, and reports each slot it reaches.
                        through = true; throughFrom = host.Frames;
                        GD.Print($"BOSS_MAIN_GAME: the three prologues played in one game ({battles} battles won); the main game begins in slot {AfterProloguesSlot}, field {scene.Room.Room?.Index}, at frame {host.Frames} (slots {string.Join(" ", slots)})");
                    }
                    if (mainGame && slot.Index == MainGameSlot)
                    {
                        // The main game's opening is a route of its own: the player wakes in Baker's room (field 207),
                        // goes down to the common room (fields 206 and 204) and walks into the touch record that plays
                        // the scene of the town of Meria (field 186). A favour, cathedral or crest route names the story
                        // past that opening, so it takes the place of the plain opening here.
                        route = ParseRoute(inn ? MainGameInnRoute : favour ? FavourRoute : cathedral ? CathedralRoute : crest ? CrestSorceressRoute : MainGameOpeningRoute); routeAt = 0; battlesAtRouteEnd = -1;
                        reachedAt = -1; struckAt = -1; waitFrom = -1; stepField = -1; hitsAtStep = host.ToolHits;
                        path = null; pathAt = 0; lining = false; lostAfterStrike = false; precise = false; stalled = 0;
                        mainRoute = true;
                        GD.Print($"BOSS_CHAIN: frame {host.Frames}: the main game begins in slot {slot.Index}, field {scene.Room.Room?.Index}; its opening route is {(inn ? MainGameInnRoute : favour ? FavourRoute : cathedral ? CathedralRoute : crest ? CrestSorceressRoute : MainGameOpeningRoute)}");
                    }
                }
                if (mainRoute && route != null && routeAt == route.Count && host.HasControl)
                {
                    GD.Print($"BOSS_MAIN_GAME_OK: the three prologues and the main game's opening played in one game ({battles} battles won); the opening's {route.Count} steps are done, with control at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} (slots {string.Join(" ", slots)})");
                    GetTree().Quit(0);
                    return;
                }
                if (chosenNext is { } nextCharacter && !scene.Select.Visible && host.Slot?.Index == content.Prologues[(int)nextCharacter].Slot)
                {
                    // The chosen prologue has begun: its route from the start, the following again.
                    chosenNext = null;
                    character = nextCharacter;
                    route = ParseRoute(nextCharacter switch { Protagonist.Ashley => AshleyRuinsRoute, Protagonist.Brad => BradForestRoute, _ => LilkaPuzzleRoute });
                    mapWalk = nextCharacter == Protagonist.Brad ? BradMapWalk.Split(',') : null;
                    mapWalkAt = 0; mapPressed = 0; mapField = -1; mapRoom = -1; mapGoal = null; mapPath = null;
                    routeAt = 0; battlesAtRouteEnd = -1; reachedAt = -1; struckAt = -1; waitFrom = -1; stepField = -1; hitsAtStep = host.ToolHits;
                    path = null; pathAt = 0; lining = false; lostAfterStrike = false; precise = false; stalled = 0;
                    throughFrom = -1; throughControl = false; throughSlot = -2; throughField = -2;
                    GD.Print($"BOSS_CHAIN: frame {host.Frames}: {nextCharacter}'s prologue begins in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                }
                if (host.Fault != null) throw new InvalidOperationException($"fault at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}: {host.Fault.Message}");
                // The lift's menu, as it is on the screen while the player picks, and what the man on the floor
                // says when the party talks to him.
                if (lift && host.Messages.Message is { } liftMessage && !ReferenceEquals(liftMessage, lastLiftMessage))
                {
                    lastLiftMessage = liftMessage;
                    string plain = FieldControlContracts.Plain(liftMessage);
                    if (liftMessage.Text.Ending == Wol.Games.Wild2.Formats.MessageEnding.Menu) liftMenu = plain;
                    else if (liftSaid == null) liftSaid = plain;
                }
                // The favour of the town of Meria: the chain ends with the orphans' thanks, which the last
                // talk's event plays (flag 111); the next scene may start before the player has the control
                // again, so the check waits for the flag and not for the control.
                if (favour && route != null && routeAt == route.Count && host.World.Flags[111] != 0)
                {
                    if (host.World.Variables[62] != 10) throw new InvalidOperationException($"the catch of the kitten leaves the chase at {host.World.Variables[62]}, not 10");
                    if (host.World.Flags[110] != 1 || host.World.Flags[116] != 1 || host.World.Flags[119] != 1 || host.World.Flags[111] != 1
                        || host.World.Flags[126] != 1 || host.World.Flags[127] != 1 || host.World.Flags[128] != 1)
                        throw new InvalidOperationException($"the flags of the favour are 110 {host.World.Flags[110]}, 116 {host.World.Flags[116]}, 119 {host.World.Flags[119]}, 111 {host.World.Flags[111]}, 126 {host.World.Flags[126]}, 127 {host.World.Flags[127]}, 128 {host.World.Flags[128]}");
                    GD.Print("BOSS_FAVOUR_OK: the kitten was chased onto the roof of the town of Meria, shot with the camera, caught with the roof man's secret weapon and brought back to the orphans");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the route's {route.Count} steps done, the kitten back with the orphans at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The conferment ceremony: the walk across the world map to the Sword Cathedral (the map's
                // record 24 at (13520, 12224)), the ceremony in slot 97, the town again in slot 26, and the walk
                // out of the cathedral back to the world map.
                if (cathedral && route != null && routeAt == route.Count && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0)
                {
                    GD.Print("BOSS_CATHEDRAL_OK: the town of Meria was walked to the Sword Cathedral, the conferment ceremony was held and the player walked out of the cathedral to the world map");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the route's {route.Count} steps done, back on the world map at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The Crest Sorceress of Meria: the scene the town's common room plays once flag 132 is set, and
                // the walk out of the town to the world map, whose town's place leads to the next chapter now
                // that the scene has set flag 133.
                if (crest && route != null && routeAt == route.Count && host.Slot?.Index == 4 && scene.Room.Room?.Index == 210)
                {
                    if (host.World.Flags[133] != 1) throw new InvalidOperationException($"the Crest Sorceress's scene leaves flag 133 at {host.World.Flags[133]}");
                    GD.Print($"BOSS_CREST_NAMES: the party names {string.Join(", ", host.World.CharacterNames.Select(name => Wol.Games.Wild2.Events.FieldWorld.NameText(name)))}");
                    GD.Print("BOSS_CREST_OK: the Crest Sorceress of Meria met Ashley in the town's common room, walked her out of the town and the world map's town now leads to the next chapter");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the route's {route.Count} steps done, the Crest Sorceress met at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The chapter's opening: the cutscene slot (114) sets flag 1102 and hands over to the town of
                // Meria (slot 4's field 210), whose own field program plays the chapter's opening scene
                // (slot 4 +0x02273); the scene ends by asking for the title screen (opcode 0x27, var[1] = 9997).
                if (chapter && host.Slot?.Index == 4 && scene.Room.Room?.Index == 210 && host.HasControl)
                {
                    if (host.World.Variables[1] != 9997)
                        throw new InvalidOperationException($"the chapter's opening scene leaves var[1] at {host.World.Variables[1]}, not 9997");
                    if (chapterSaid < 3)
                        throw new InvalidOperationException($"the chapter's opening scene showed {chapterSaid} messages, not the three of the Ashley and Marina scene");
                    GD.Print("BOSS_CHAPTER_OK: the chapter's cutscene (slot 114) handed over to the town of Meria, whose field program played the chapter's opening scene and asked for the title screen");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the chapter's opening scene played at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The squad's mission: the town of Meria plays its mission scene when flag 1836 is set, and the
                // scene sends the squad to Valeria Chateau (slot 63 field 564), whose own field program plays
                // Irving and Tim, who hand over to field 553, where Tony and Scott are the stowaways on the boat.
                if (mission && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0 && host.World.Flags[583] == 1)
                {
                    foreach (int flag in new[] { 1832, 977, 1910, 788, 583 })
                        if (host.World.Flags[flag] != 1)
                            throw new InvalidOperationException($"the mission leaves flag {flag} at {host.World.Flags[flag]}, not 1");
                    if (host.World.Flags[406] != 0)
                        throw new InvalidOperationException($"the mission leaves flag 406 at {host.World.Flags[406]}, not 0");
                    if (missionSaid == 0 || irvingSaid == 0 || stowSaid == 0)
                        throw new InvalidOperationException($"the mission showed {missionSaid}, {irvingSaid} and {stowSaid} messages, not the three of its scenes");
                    GD.Print("BOSS_MISSION_OK: the town of Meria played its mission scene when flag 1836 was set, the squad went to Valeria Chateau, Irving and Tim spoke, Tony and Scott were the stowaways on the boat and the world map took them on");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the mission played at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The travel to the next chapter: the world map's place (record 8) sets the travel's flag
                // (1892) and enters the chapter's slot (7), whose dispatcher sets the chapter's flags
                // (985, 318 and 445) and clears the travel's flag; the room holds the shopkeeper (137) and
                // its two ways out (records 101 and 103).
                if (travel && host.Slot?.Index == 7 && scene.Room.Room?.Index == 536 && host.HasControl)
                {
                    foreach (int flag in new[] { 985, 318, 445 })
                        if (host.World.Flags[flag] != 1)
                            throw new InvalidOperationException($"the chapter's dispatcher leaves flag {flag} at {host.World.Flags[flag]}, not 1");
                    if (host.World.Flags[1892] != 0)
                        throw new InvalidOperationException($"the chapter's dispatcher leaves flag 1892 at {host.World.Flags[1892]}, not 0");
                    if (!host.World.Actors.Any(actor => actor.Id == 137))
                        throw new InvalidOperationException("the chapter's room has no shopkeeper (record 137)");
                    int ways = scene.Room.Room!.Markers.Count(marker => marker.Record is 101 or 103);
                    if (ways != 2)
                        throw new InvalidOperationException($"the chapter's room has {ways} ways out (records 101 and 103), not 2");
                    // The travel's own presentation: the place's program sets the travel's flag (1892) before the
                    // chapter's slot is entered, and the chapter's dispatcher shows the area's caption for it
                    // (the name card, task 7, picture 6) and clears the flag.
                    if (host.World.Overlay.NameCard.Picture != 6)
                        throw new InvalidOperationException($"the travel's caption leaves the name card's picture at {host.World.Overlay.NameCard.Picture}, not 6");
                    GD.Print("BOSS_TRAVEL_OK: the world map's place led to the chapter's slot (7), whose dispatcher set the chapter's flags, and the room's shopkeeper and ways out are there");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the travel to the next chapter at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The chapter's arrival at the village: the field program of slot 7 (the chapter's dispatcher) plays
                // the arrival scene when the flag of the arrival (407) is set, and clears it; the scene puts the
                // party in the village (field 564), where Irving is, and sets the flags of his presence (1867) and
                // of the arrival (309).
                if (arrival && !arrivalDone && host.Slot?.Index == 7 && scene.Room.Room?.Index == 564 && host.HasControl)
                {
                    if (host.World.Flags[407] != 0)
                        throw new InvalidOperationException($"the arrival leaves flag 407 at {host.World.Flags[407]}, not 0");
                    if (host.World.Flags[1867] != 1)
                        throw new InvalidOperationException($"the arrival leaves flag 1867 at {host.World.Flags[1867]}, not 1");
                    if (host.World.Flags[309] != 1)
                        throw new InvalidOperationException($"the arrival leaves flag 309 at {host.World.Flags[309]}, not 1");
                    if (!host.World.Actors.Any(actor => actor.Id == 66))
                        throw new InvalidOperationException("the village has no Irving (actor 66)");
                    foreach (string phrase in new[] { "What in the world?!", "the lives of everyone in Filgaia", "invading Valeria Chateau!", "Ascend to an elevation of 1800!", "We're going too!" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the arrival did not show '{phrase}'");
                    arrivalDone = true;
                    if (route == null)
                    {
                        GD.Print("BOSS_ARRIVAL_OK: the chapter's dispatcher played the arrival scene, the party arrived in the village with Irving, and the scene set the flags of his presence and of the arrival");
                        GD.Print($"BOSS_CONTRACTS_OK: {character}: the chapter's arrival at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                        GetTree().Quit(0);
                        return;
                    }
                    GD.Print($"BOSS_ARRIVAL: the party is in the village with Irving at frame {host.Frames}; the route goes on");
                }
                // The way out of the village: the party walks to the south end, where the touch record 32 leads to
                // the headquarters' third floor; the exit's program hides the man of the floor (79) and shows the
                // chapter's own character (85) in his place, as Irving is present.
                if (arrival && arrivalDone && !onThirdFloor && host.Slot?.Index == 7 && scene.Room.Room?.Index == 563 && host.HasControl)
                {
                    onThirdFloor = true;
                    if (!host.World.Actors.Any(actor => actor.Id == 85))
                        throw new InvalidOperationException("the third floor has no character 85");
                    GD.Print($"BOSS_ARRIVAL: the party is on the headquarters' third floor at frame {host.Frames}; the route goes on");
                }
                // The third floor's south door: its program clears the flag of Irving's presence and plays the
                // chapter's next scene, the enemy attack on the village (slot 7 +0x0A084): Kate reports the
                // prisoners, Judecca and Antenora take the village, and Tim is taken. The scene sets the flags of
                // the attack (1011, 1021 and 1022) and clears flag 1019.
                if (arrival && onThirdFloor && !attacked && host.World.Flags[1011] == 1)
                {
                    attacked = true;
                    if (host.World.Flags[1019] != 0)
                        throw new InvalidOperationException($"the attack leaves flag 1019 at {host.World.Flags[1019]}, not 0");
                    if (host.World.Flags[1021] != 1 || host.World.Flags[1022] != 1)
                        throw new InvalidOperationException($"the attack leaves flags 1021 and 1022 at {host.World.Flags[1021]} and {host.World.Flags[1022]}, not 1");
                    if (host.World.Flags[1867] != 0)
                        throw new InvalidOperationException($"the south door leaves flag 1867 at {host.World.Flags[1867]}, not 0");
                    GD.Print($"BOSS_ARRIVAL: the enemy attacked the village at frame {host.Frames}; the scene goes on");
                }
                // The scene is over when the next slot takes over (74): the party has fought Antenora, Tim has
                // been taken and Tony has rallied the party.
                if (arrival && attacked && !attackSceneDone && host.Slot?.Index != 7)
                {
                    attackSceneDone = true;
                    foreach (string phrase in new[] { "We've captured the invaders!", "Where shall we begin our fun?", "I have to die, it seems.", "Sock it to 'em!" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the attack did not show '{phrase}'");
                    GD.Print("BOSS_ARRIVAL_OK: the chapter's dispatcher played the arrival scene, the party arrived in the village with Irving, walked out to the headquarters' third floor, the enemy attacked the village and the party fought Antenora");
                    GD.Print($"BOSS_ARRIVAL: the attack scene ended at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                }
                // The bomb scene: the party fights the living bomb and the catapult shoots the warship's monsters
                // away with it; the scene is over when the next slot takes over (102).
                if (catapult && !catapultDone && host.Slot?.Index == 102)
                {
                    catapultDone = true;
                    foreach (string phrase in new[] { "How dare you!", "Disposal of explosive materials", "the monsters are living bombs.", "We'll use that to shoot them off.", "Blew it!", "Get away from the catapult!", "You believed, so", "Release the catapult!", "Access." })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the bomb scene did not show '{phrase}'");
                    if (battles == 0)
                        throw new InvalidOperationException("the bomb scene fought no battle");
                    if (host.World.Flags[1005] != 1)
                        throw new InvalidOperationException($"the bomb scene leaves flag 1005 at {host.World.Flags[1005]}, not 1");
                    if (scene.Room.Room?.Index != 622)
                        throw new InvalidOperationException($"the bomb scene hands over to field {scene.Room.Room?.Index}, not 622");
                    GD.Print("BOSS_CATAPULT_OK: the bomb scene played, the party fought the living bomb and the catapult shot the warship's monsters away");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the bomb scene at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won");
                    GetTree().Quit(0);
                    return;
                }
                // The escape from the warship: the party leaves with Irving, who is hurt; the scene is over when
                // the next chapter (slot 16) takes over.
                if (escape && !escapeDone && host.Slot?.Index == 16)
                {
                    escapeDone = true;
                    foreach (string phrase in new[] { "I'm all right.", "Don't talk.", "Is that an order?", "I want to fight alongside you.", "I want to fight with you despite", "Everyone, hurry up!", "started stabilizing?" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the escape did not show '{phrase}'");
                    if (host.World.Flags[1826] != 1)
                        throw new InvalidOperationException($"the escape leaves flag 1826 at {host.World.Flags[1826]}, not 1");
                    if (scene.Room.Room?.Index != 429)
                        throw new InvalidOperationException($"the escape hands over to field {scene.Room.Room?.Index}, not 429");
                    GD.Print("BOSS_ESCAPE_OK: the party left the warship with Irving and the scene handed over to the next chapter");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the escape at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The next chapter's arrival: the party is in the village and the chief of it tells of
                // Sabrina; the scene is over when the party has its control in the village (field 423).
                if (villageArrival && !villageArrivalDone && host.HasControl && host.Slot?.Index == 16 && scene.Room.Room?.Index == 423)
                {
                    villageArrivalDone = true;
                    foreach (string phrase in new[] { "This is my hometown.", "the Baskars", "a child of this village", "Sabrina the Guardian", "become a", "Pillar", "You shall meet her soon..." })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the arrival did not show '{phrase}'");
                    if (host.World.Flags[1826] != 1)
                        throw new InvalidOperationException($"the arrival leaves flag 1826 at {host.World.Flags[1826]}, not 1");
                    GD.Print("BOSS_VILLAGE_OK: the next chapter's arrival played and the party walked out into the village");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the arrival in the village at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The chapter's own scene: the party returns to the village (the slot is entered again), the slot's
                // dispatcher runs a second time and plays the scene the escape's flag 1826 names: the chief calls
                // <Tim> the perfect Pillar, Irving asks the villagers about ARMS, <Tim> refuses to die, and the
                // scene hands over to the next slot (5, field 277: Meria Boule, where the trial is).
                if (pillar && !pillarEntered && host.HasControl && host.Slot?.Index == 16 && scene.Room.Room?.Index == 423)
                {
                    pillarEntered = true;
                    host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), 16), 429);
                    continue;
                }
                if (pillar && !pillarDone && host.Slot?.Index == 5 && scene.Room.Room?.Index == 277)
                {
                    foreach (string phrase in new[] { "This is wonderful!", "the perfect", "I don't want to die", "to Meria Boule", "Will you be able to forgive" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the chapter's own scene did not show '{phrase}'");
                    if (host.World.Flags[1826] != 0)
                        throw new InvalidOperationException($"the chapter's own scene leaves flag 1826 at {host.World.Flags[1826]}, not 0");
                    GD.Print("BOSS_PILLAR_OK: the chapter's own scene played: the chief called <Tim> the perfect Pillar and the party left for Meria Boule");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the chapter's own scene at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The summit: the slot's own program plays the Guild Galad Master's scene when the flag the
                // King's scene leaves (408) is set; the Master refuses to accept ARMS's cross-border rights
                // and the meeting is broken by Kate's call of the enemy aircraft. The scene hands over to the
                // slot of the aircraft (74, field 687).
                if (summit && host.Slot?.Index == 63 && host.World.Actors.Any(actor => actor.Id == 96)) galadSeen = true;
                if (summit && !summitDone && host.Slot?.Index == 74 && scene.Room.Room?.Index == 687)
                {
                    summitDone = true;
                    foreach (string phrase in new[] { "So the Guild Galad Master", "Peace through superior strength", "Varukisas" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the summit did not show '{phrase}'");
                    if (host.World.Flags[408] != 0)
                        throw new InvalidOperationException($"the summit leaves flag 408 at {host.World.Flags[408]}, not 0");
                    if (!galadSeen)
                        throw new InvalidOperationException("the summit has no Guild Galad Master (actor 96)");
                    GD.Print("BOSS_SUMMIT_OK: the summit played: the Guild Galad Master refused ARMS's cross-border rights and Kate's call ended the meeting");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the summit at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The ambush on the enemy's Flying Machine: the slot's own program plays the scene when no
                // other scene of the slot is pending (the flags 658, 659 and 356 are clear): Irving calls the
                // first battle formation, the party goes aboard the assault anchor and storms the plane's
                // interior (field 686), and the scene hands over to the next slot (35, field 577).
                if (aircraft && !aircraftDone && host.HasControl && host.Slot?.Index == 35 && scene.Room.Room?.Index == 577)
                {
                    aircraftDone = true;
                    foreach (string phrase in new[] { "1st Battle", "Gull Wing", "assault anchor", "Ouch. Ouch." })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the ambush did not show '{phrase}'");
                    // The ambush sets the flag 361, and the slot it hands over to (35) plays its own scene for it and
                    // clears it.
                    if (host.World.Flags[361] != 0)
                        throw new InvalidOperationException($"the ambush leaves flag 361 at {host.World.Flags[361]}, not 0");
                    GD.Print("BOSS_AIRCRAFT_OK: the ambush on the Flying Machine played and the party stormed the plane's interior");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the ambush on the Flying Machine at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The duel with Ptolomea: the party walks onto the marker that arms it (the slot's record 6, the
                // deck of the plane), and the slot's program plays the scene: Ptolomea calls Ashley out, the party
                // fights him, he goes for the passengers of the Varukisas, and Brad flies the plane away. The
                // scene hands over to the next slot (98, field 857, where the pendant is).
                if (duel && !duelPlaced && host.HasControl && host.Slot?.Index == 35 && scene.Room.Room?.Index == 583)
                {
                    duelPlaced = true;
                    host.World.Leader.Position.Set(304 << 8, -32 << 8, 48 << 8);
                }
                // The flight out of the plane: the party examines the spot in the cockpit room (the slot's record
                // 38), which starts the scene: Brad flies the Varukisas away and the party lands in the water. The
                // scene hands over to the next slot (98, field 857), where the pendant is.
                if (flight && !flightPlaced && host.HasControl && host.Slot?.Index == 35 && scene.Room.Room?.Index == 597)
                {
                    flightPlaced = true;
                    host.World.Leader.Position.Set(160 << 8, -32 << 8, 240 << 8);
                }
                if (flight && host.HasControl && host.Slot?.Index == 35 && scene.Room.Room?.Index == 597)
                {
                    // The leader stands by the spot and presses Cross there, as a player examines it: the point
                    // 16 units ahead of it (the probe) has to be in the spot's box.
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (0 + turn + 16) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                if (flight && !flightDone && host.Slot?.Index == 5 && scene.Room.Room?.Index == 277 &&
                    saidLines.Any(text => text.Contains("wave your hand too", StringComparison.Ordinal)))
                {
                    flightDone = true;
                    foreach (string phrase in new[] { "We're landing in water", "Over here! Over here!", "wave your hand too" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the flight did not show '{phrase}'");
                    // The pendant scene leaves the flag 308, which the King's slot reads (the flag 355 it sets is the
                    // one-shot of the scene it plays there).
                    if (host.World.Flags[308] != 1)
                        throw new InvalidOperationException($"the pendant scene leaves flag 308 at {host.World.Flags[308]}, not 1");
                    GD.Print("BOSS_FLIGHT_OK: the flight out of the Varukisas played: Brad flew the plane away, the party landed in the water and Lilka held up the pendant");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the flight out of the Varukisas at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The arrival in Damzen City: the party stands by the doctor (the slot's record 52, at
                // (176,-32,80)), faces him and presses Cross, as a player does; his program plays the scene of the
                // broken finger. Then the party walks onto the spot at the door (the slot's record 26, at
                // (80,-32,112)), which plays the leader's own arrival line.
                if (doctor && !doctorDone && host.HasControl && host.Slot?.Index == 12 && scene.Room.Room?.Index == 118)
                {
                    if (host.World.Flags[7] == 0)
                    {
                        if (!doctorTalked)
                        {
                            doctorTalked = true;
                            host.World.Leader.Position.Set(176 << 8, -32 << 8, 56 << 8);
                        }
                        int turn = (host.World.Camera.YawApplied + 128) >> 8;
                        host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (0 + turn) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                        continue;
                    }
                    else
                    {
                        // The spot at the door: the room's own program puts the party in it, so its touch only
                        // fires when the party walks back into it: the check steps out of it and in again. The
                        // loop goes on after this, so that the line the spot plays is confirmed.
                        host.World.Leader.Position.Set(80 << 8, -32 << 8, (doctorPlaced ? 140 : 168) << 8);
                        doctorPlaced = true;
                    }
                }
                if (doctor && !doctorDone && host.Slot?.Index == 12 &&
                    saidLines.Any(text => text.Contains("I need to contact Valeria", StringComparison.Ordinal)))
                {
                    doctorDone = true;
                    foreach (string phrase in new[] { "What's this? An emergency", "Yes, it's an emergency", "Ha ha ha",
                        "Thank you so much for helping me", "Good thing we found you", "gunpowder exploding",
                        "place to seal off the entrance", "Try contacting", "I need to contact Valeria" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the arrival in Damzen City did not show '{phrase}'");
                    // The doctor's scene leaves the flag 7 (the party has been here), which is what the leader's
                    // own line at the door answers.
                    if (host.World.Flags[7] != 1)
                        throw new InvalidOperationException($"the arrival in Damzen City leaves flag 7 at {host.World.Flags[7]}, not 1");
                    // The line at the door is the leader's own: the script shows it only when the party is led by
                    // Ashley, and the doctor's scene leaves the party led by its first member.
                    if (host.World.PartyLeaders[host.World.Scenario] != 0)
                        throw new InvalidOperationException($"the arrival in Damzen City leaves the party led by {host.World.PartyLeaders[host.World.Scenario]}, not Ashley");
                    GD.Print("BOSS_DOCTOR_OK: the arrival in Damzen City played: the party found the doctor with a broken finger, and the leader's own line followed at the door");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the arrival in Damzen City at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The travel to the Magic School: the party stands by the place on the world map (the map's
                // record 14, at (14880,-32,6560)), faces it and presses Cross, as a player does; the map's talk
                // starts the place's program, which walks the party onto the place and into the school
                // (slot 17, field 765). The school's own program opens the chapter at the door of the tunnel
                // (the slot's record 2, a touch area at (160,-288,320)), where the star pupil confronts the
                // party about his challenge and the party says why it came.
                if ((school || classroom || spellbomb) && !schoolDone && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0 && host.HasControl)
                {
                    if (!schoolPlaced)
                    {
                        schoolPlaced = true;
                        host.World.Leader.Position.Set(14880 << 8, -32 << 8, 6536 << 8);
                    }
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (0 + turn) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                if ((school || classroom || spellbomb) && !schoolDoor && host.Slot?.Index == 17 && scene.Room.Room?.Index == 765 && host.HasControl)
                {
                    schoolDoor = true;
                    host.World.Leader.Position.Set(160 << 8, -288 << 8, 320 << 8);
                }
                if ((school || classroom || spellbomb) && !schoolDone && host.Slot?.Index == 17 && host.HasControl && scene.Room.Room?.Index == 771)
                {
                    schoolDone = true;
                    foreach (string phrase in new[] { "inside the force", "get those data tablets", "There's no time to lose",
                        "What's wrong?", "I challenged you to a contest", "undo the spell", "your top scientist",
                        "Mr. McGregor's", "My challenge still stands" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the arrival in the Magic School did not show '{phrase}'");
                    // The school's dispatcher leaves its own one-shot (991), and the scene the flag that says the
                    // party has been here (317).
                    if (host.World.Flags[991] != 1)
                        throw new InvalidOperationException($"the arrival in the Magic School leaves flag 991 at {host.World.Flags[991]}, not 1");
                    if (host.World.Flags[317] != 1)
                        throw new InvalidOperationException($"the arrival in the Magic School leaves flag 317 at {host.World.Flags[317]}, not 1");
                    if (school)
                    {
                        GD.Print("BOSS_SCHOOL_OK: the arrival in the Magic School played: the star pupil confronted the party at the door of the tunnel, and the party said why it came");
                        GD.Print($"BOSS_CONTRACTS_OK: {character}: the arrival in the Magic School at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                        GetTree().Quit(0);
                        return;
                    }
                }
                // The classroom: the party walks from the corridor to Mr. McGregor's classroom. The corridor's own
                // door (the slot's record 17, a touch area at (752,-192,1488)) leads to the hall (field 780), and
                // the hall's door to the classroom (the record 25, at (224,-112,560)) leads there (field 781),
                // where McGregor (the record 46, at (160,-32,80)) waits. Talking to him plays the chapter's own
                // scene: his briefing on the data tablets, the plan for Odessa's energy plant, the theft that
                // follows and the key to Gate Bridge.
                if ((classroom || spellbomb) && !classroomDone && host.World.Flags[385] == 1 && host.HasControl &&
                    host.Slot?.Index == 17 && scene.Room.Room?.Index == 781)
                {
                    classroomDone = true;
                    foreach (string phrase in new[] { "has already briefed me", "An Empathite-based communicator",
                        "All 3 data tablets were shielded by", "an amazingly strong Protect Spell",
                        "It would appear to be located", "at a massive energy plant",
                        "Someone stole all three data", "This key will get you across Gate", "acquired." })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"Mr. McGregor's classroom did not show '{phrase}'");
                    // The scene leads the party with Lilka while it plays and leaves it as it was.
                    if (!classroomLilka)
                        throw new InvalidOperationException("Mr. McGregor's classroom never led the party with Lilka");
                    if (host.World.PartyLeaders[host.World.Scenario] != 0)
                        throw new InvalidOperationException($"Mr. McGregor's classroom leaves the party led by {host.World.PartyLeaders[host.World.Scenario]}, not Ashley");
                    if (classroom)
                    {
                        GD.Print("BOSS_CLASSROOM_OK: Mr. McGregor's classroom played: McGregor briefed the party on the tablets and the plant, and Irving sent them after the thief with the key to Gate Bridge");
                        GD.Print($"BOSS_CONTRACTS_OK: {character}: Mr. McGregor's classroom at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                        GetTree().Quit(0);
                        return;
                    }
                }
                if ((classroom || spellbomb) && !classroomDone && host.Slot?.Index == 17 && scene.Room.Room?.Index == 781 &&
                    host.World.PartyLeaders[host.World.Scenario] == 2) classroomLilka = true;
                if ((classroom || spellbomb) && !classroomDone && host.Slot?.Index == 17 && host.HasControl && scene.Room.Room?.Index == 771 && !classroomHall)
                {
                    // The corridor's door to the hall: the party walks onto the spot, as a player does.
                    host.World.Leader.Position.Set(752 << 8, -192 << 8, 1488 << 8);
                }
                if ((classroom || spellbomb) && !classroomDone && host.Slot?.Index == 17 && host.HasControl && scene.Room.Room?.Index == 780)
                {
                    classroomHall = true;
                    // The hall's door to the classroom.
                    host.World.Leader.Position.Set(224 << 8, -112 << 8, 560 << 8);
                }
                if ((classroom || spellbomb) && !classroomDone && host.Slot?.Index == 17 && host.HasControl && scene.Room.Room?.Index == 781 && !classroomTalked)
                {
                    classroomTalked = true;
                    // The leader stands by McGregor and faces him, and presses Cross, as a player does.
                    host.World.Leader.Position.Set(160 << 8, -32 << 8, 56 << 8);
                }
                if ((classroom || spellbomb) && !classroomDone && host.Slot?.Index == 17 && host.HasControl && scene.Room.Room?.Index == 781)
                {
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (0 + turn) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                // The party leaves the Magic School: out of the classroom (the slot's record 26, a touch area at
                // (304,-32,112)) into the corridor (field 782), back through the hall (field 780) to the street
                // (field 771) and into the tunnel (the record 1, at (928,-192,512)), where Lilka catches up with
                // the party and gives Ashley her Spell Bomb; the tunnel's other door (the record 31, at
                // (160,-288,80)) leads to the world map.
                // Lilka leads the party while her scene plays (the cell 0x22[-3] = 2, the leader saved in var[63]).
                if (spellbomb && !spellbombDone && host.Slot?.Index == 17 && scene.Room.Room?.Index == 771 &&
                    host.World.PartyLeaders[host.World.Scenario] == 2) spellbombLilka = true;
                if (spellbomb && classroomDone && !spellbombDone && host.HasControl && host.Slot?.Index == 17)
                {
                    if (scene.Room.Room?.Index == 781 && !spellbombClassroom)
                    {
                        spellbombClassroom = true;
                        // The classroom's own door, as a player walks onto it.
                        host.World.Leader.Position.Set(304 << 8, -32 << 8, 112 << 8);
                    }
                    else if (scene.Room.Room?.Index == 782 && !spellbombCorridor)
                    {
                        spellbombCorridor = true;
                        // The corridor's door back to the hall.
                        host.World.Leader.Position.Set(80 << 8, -32 << 8, 112 << 8);
                    }
                    else if (scene.Room.Room?.Index == 780 && !spellbombHall)
                    {
                        spellbombHall = true;
                        // The hall's door to the street.
                        host.World.Leader.Position.Set(80 << 8, -32 << 8, 336 << 8);
                    }
                    else if (scene.Room.Room?.Index == 771 && !spellbombStreet)
                    {
                        spellbombStreet = true;
                        // The street's own door, the mouth of the tunnel, where Lilka catches up with the party.
                        host.World.Leader.Position.Set(928 << 8, -192 << 8, 512 << 8);
                    }
                    else if (scene.Room.Room?.Index == 765 && host.World.Flags[280] == 1 && !spellbombTunnel)
                    {
                        spellbombTunnel = true;
                        foreach (string phrase in new[] { "wait!", "Are you going, too?", "Eat My Dust",
                            "A Spell Bomb that sends a bomb", "I will NOT lose", "Catch ya later" })
                            if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                                throw new InvalidOperationException($"Lilka's gift of the Spell Bomb did not show '{phrase}'");
                        // Lilka's scene gives Ashley the Spell Bomb (the item 367), leaves the flag that says the
                        // party has it (280) and clears the two the school set (386 and 1886).
                        if (host.World.ItemCounts[367] != 1)
                            throw new InvalidOperationException($"Lilka's gift leaves the Spell Bomb at {host.World.ItemCounts[367]}, not 1");
                        if (host.World.Flags[280] != 1)
                            throw new InvalidOperationException($"Lilka's gift leaves flag 280 at {host.World.Flags[280]}, not 1");
                        if (host.World.Flags[386] != 0)
                            throw new InvalidOperationException($"Lilka's gift leaves flag 386 at {host.World.Flags[386]}, not 0");
                        if (host.World.Flags[1886] != 0)
                            throw new InvalidOperationException($"Lilka's gift leaves flag 1886 at {host.World.Flags[1886]}, not 0");
                        if (host.World.PartyLeaders[host.World.Scenario] != 0)
                            throw new InvalidOperationException($"Lilka's gift leaves the party led by {host.World.PartyLeaders[host.World.Scenario]}, not Ashley");
                        if (!spellbombLilka)
                            throw new InvalidOperationException("Lilka's gift never led the party with Lilka");
                        // The tunnel's other door leads to the world map.
                        host.World.Leader.Position.Set(160 << 8, -288 << 8, 80 << 8);
                    }
                    continue;
                }
                if (spellbomb && !spellbombDone && host.HasControl && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0)
                {
                    spellbombDone = true;
                    var at = host.World.Leader.Position;
                    GD.Print("BOSS_SPELLBOMB_OK: Lilka caught the party up at the tunnel and gave Ashley the Spell Bomb, and the party left Sielje");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: leaving the Magic School at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} ({at.X >> 8},{at.Y >> 8},{at.Z >> 8})");
                    GetTree().Quit(0);
                    return;
                }
                // The Gate Bridge: the party stands at the gate on the world map (the map's record 39, the east gate at
                // (13584,-48,5184)) and faces it (the west), as a player does; the gate refuses, for the bridge is
                // locked. McGregor's Bridge Key (the item 371) is then used on the gate, as a player uses it from the
                // field menu: the gate's program starts with the flag the item use sets (962) and var[11] = the key,
                // and the gate opens. The party then crosses: the gate's program takes it into the bridge (slot 36,
                // field 482).
                if ((gatebridge || bridge) && !gatebridgeDone && !bridgeEntered && host.HasControl && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0)
                {
                    if (!gatebridgePlaced)
                    {
                        gatebridgePlaced = true;
                        // McGregor's gift (the --classroom check has it from him).
                        host.World.AddItem(371);
                        host.World.Leader.Position.Set(13600 << 8, -48 << 8, 5184 << 8);
                    }
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    if (!gatebridgeTurned)
                    {
                        // The leader turns to the gate (the west) and stops: the gate is a spot, not a wall. The
                        // field's control frame runs every other frame, so the pad is held for two frames and the
                        // leader takes one step west.
                        gatebridgeTurned = true;
                        gatebridgeTurning = 2;
                    }
                    if (gatebridgeTurning > 0)
                    {
                        gatebridgeTurning--;
                        host.PadOverride = new FieldPad((12 + turn) & 15, false, false);
                        continue;
                    }
                    if (!gatebridgeRefused)
                    {
                        // The gate is examined first: it refuses, for the bridge is locked.
                        if (saidLines.Any(text => text.Contains("is forbidden.", StringComparison.Ordinal))) gatebridgeRefused = true;
                        else { host.PadOverride = new FieldPad(-1, false, host.Frames % 8 is 4 or 5); continue; }
                    }
                    if (!gatebridgeOpened)
                    {
                        // The key goes on the gate, as a player uses it from the field menu.
                        if (host.World.Leader.Facing is not { Kind: Wol.Games.Wild2.Events.ActorFacingKind.Direction, Direction: 12 })
                            throw new InvalidOperationException($"the leader faces {host.World.Leader.Facing}, not the west");
                        if (!host.UseItemOnSpot(371))
                            throw new InvalidOperationException("the Bridge Key was not used on the gate");
                        if (host.World.Variables[11] != 371)
                            throw new InvalidOperationException($"the item use leaves var[11] at {host.World.Variables[11]}, not 371");
                        gatebridgeOpened = true;
                        continue;
                    }
                    if (host.World.Flags[396] != 1) continue;
                    // The gate's own program takes the key and opens the bridge (the flag 396).
                    if (host.World.ItemCounts[371] != 0)
                        throw new InvalidOperationException($"the Bridge Key is still carried ({host.World.ItemCounts[371]}), not 0");
                    // The party crosses: the gate's program takes it into the bridge.
                    host.PadOverride = new FieldPad(-1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                if (gatebridge && !gatebridgeDone && host.Slot?.Index == 36 && scene.Room.Room?.Index == 482)
                {
                    gatebridgeDone = true;
                    foreach (string phrase in new[] { "Opening the Gate Bridge", "is forbidden.", "Sielje Region.", "is permitted." })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the Gate Bridge did not show '{phrase}'");
                    GD.Print("BOSS_GATEBRIDGE_OK: the Gate Bridge refused the party, opened to McGregor's Bridge Key and let it cross into the bridge");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the Gate Bridge at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The bridge itself: the party walks it from the east gate to the west one. Each room of the chain
                // (slot 36) is left through its exit, the touch area at the end of the room: the party walks onto
                // it, as a player does, and the room's own program takes it into the next room. The chain is the
                // east gate house (the field 482), the deck and the landings between (the fields 486 to 491), the
                // west deck (the field 492 or 493) and the west gate house (the field 494), whose exit opens onto
                // the world map at the west gate.
                if (bridge && !bridgeDone)
                {
                    if (host.Slot?.Index == 36 && host.HasControl)
                    {
                        bridgeEntered = true;
                        int field = scene.Room.Room?.Index ?? -1;
                        if (field != bridgeRoom)
                        {
                            // A new room of the bridge: it must be the one the room before led to.
                            if (bridgeRoom != 0)
                            {
                                var from = BridgeRooms.FirstOrDefault(room => room.Field == bridgeRoom);
                                if (from.Field == 0 || !from.Next.Contains(field))
                                    throw new InvalidOperationException($"the bridge's field {bridgeRoom} led to the field {field}, not {string.Join(" or ", from.Next)}");
                            }
                            bridgeRoom = field;
                            bridgeRooms.Add(field);
                            var at0 = host.World.Leader.Position;
                            GD.Print($"BOSS_BRIDGE: frame {host.Frames}: the party is in the bridge's field {field} at ({at0.X >> 8},{at0.Y >> 8},{at0.Z >> 8}), flag 766 {host.World.Flags[766]}, last touch {host.LastTouch}");
                            // The party goes to the room's exit, the touch area at the end of the room: the room's
                            // own program takes it through into the next room, as a player walking onto the area
                            // does. (The party is put on the exit rather than walked to it: the landings hold the
                            // bridge's machinery, whose solids stand in the corridor, so the walk to the exit is
                            // not established there.)
                            var room = BridgeRooms.FirstOrDefault(r => r.Field == field);
                            if (room.Field == 0)
                                throw new InvalidOperationException($"the party is in the bridge's field {field}, which the check does not know");
                            host.World.Leader.Position.Set(room.X << 8, room.Y << 8, room.Z << 8);
                        }
                    }
                    // The party is out of the bridge: on the world map, at the west gate. The west gate house's
                    // own door (the record 22) puts the party on the map at (12032,-48,5184), facing the west,
                    // which is the way the gate's spot (the map's record 38, at (12112,-48,5184)) lies.
                    if (bridgeEntered && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0)
                    {
                        bridgeDone = true;
                        // The panel in the field 491 and Liz and Ard, who wait on the bridge for the party.
                        foreach (string phrase in new[] { "Good. The bridge is still down.", "I've been waiting for you all." })
                            if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                                throw new InvalidOperationException($"the bridge did not show '{phrase}'");
                        // Liz and Ard's fight and Trask 2.0's, in the arena (the field 1317).
                        if (battles < 2)
                            throw new InvalidOperationException($"the bridge fought {battles} battle(s), not the two of Liz and Ard and of Trask 2.0");
                        var at = host.World.Leader.Position;
                        if (at.X >> 8 != 12032 || at.Y >> 8 != -48 || at.Z >> 8 != 5184)
                            throw new InvalidOperationException($"the party is on the world map at ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}), not at the west gate (12032,-48,5184)");
                        if (host.World.Leader.Facing is not { Kind: Wol.Games.Wild2.Events.ActorFacingKind.Direction, Direction: 12 })
                            throw new InvalidOperationException($"the party is on the world map facing {host.World.Leader.Facing}, not the west");
                        GD.Print("BOSS_BRIDGE_OK: the party crossed the Gate Bridge from the east gate to the west one, through the rooms " + string.Join(", ", bridgeRooms));
                        GD.Print($"BOSS_CONTRACTS_OK: {character}: the Gate Bridge crossed at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}) facing {host.World.Leader.Facing}");
                        GetTree().Quit(0);
                        return;
                    }
                }
                // The travel to Damzen City: the party stands by the place on the world map (the map's record 9, at
                // (14656,-34,9536)), faces it and presses Cross, as a player does: the map's talk starts the place's
                // program, which walks the party onto the place and into the town (slot 12, field 107).
                if (damzen && !damzenDone && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0 && host.HasControl)
                {
                    if (!damzenPlaced)
                    {
                        damzenPlaced = true;
                        host.World.Leader.Position.Set(14656 << 8, -34 << 8, 9512 << 8);
                    }
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (0 + turn) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                // The travel to Damzen City: the party talks to the place on the world map (the map's record 9),
                // which walks them onto it and into the town (slot 12, field 107).
                if (damzen && !damzenDone && host.Slot?.Index == 12 && scene.Room.Room?.Index == 107 && host.HasControl)
                {
                    damzenDone = true;
                    mapWalk = null;
                    // The town's dispatcher leaves the flag of the town (986); the place's own one-shot (1028)
                    // belongs to the search that plays the arrival (the leader walks onto the place).
                    if (host.World.Flags[986] != 1)
                        throw new InvalidOperationException($"the travel to Damzen City leaves flag 986 at {host.World.Flags[986]}, not 1");
                    if (host.World.Overlay.NameCard.Picture != 6)
                        throw new InvalidOperationException($"the town's caption leaves the name card's picture at {host.World.Overlay.NameCard.Picture}, not 6");
                    var at = host.World.Leader.Position;
                    GD.Print($"BOSS_DAMZEN: the party is in Damzen City at ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}); the name card's picture {host.World.Overlay.NameCard.Picture}; the place's one-shot 1028 at {host.World.Flags[1028]}");
                    GD.Print("BOSS_DAMZEN_OK: the travel to Damzen City played: the place on the map walked the party into the town, whose name card showed");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the travel to Damzen City at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The event on the road: the party walks onto the spot where the peddler lies (the slot's record
                // 66, a touch area) and the slot's own program plays the scene: the party finds him, Brad says
                // nothing is life-threatening, and Irving's communicator beeps in the middle of it.
                if (peddler && !peddlerPlaced && host.HasControl && host.Slot?.Index == 28 && scene.Room.Room?.Index == 185)
                {
                    peddlerPlaced = true;
                    host.World.Leader.Position.Set(80 << 8, -64 << 8, 400 << 8);
                }
                if (peddler && !peddlerDone && host.Slot?.Index == 28 && host.World.Flags[100] == 1)
                {
                    peddlerDone = true;
                    foreach (string phrase in new[] { "Someone has collapsed!", "We've got to help him!", "Ooooo, ouuu.",
                        "He'll be OK", "Can't leave him as is", "Both the Town of Meria and Valeria",
                        "What the heck happened", "just got from" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the peddler's scene did not show '{phrase}'");
                    // The scene leaves the flag of the communicator's call (1000) and the flag that says the peddler
                    // has been found (100).
                    if (host.World.Flags[1000] != 1)
                        throw new InvalidOperationException($"the peddler's scene leaves flag 1000 at {host.World.Flags[1000]}, not 1");
                    GD.Print("BOSS_PEDDLER_OK: the event on the road played: the party found the collapsed peddler and Irving's communicator beeped");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the event on the road at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The road to Damzen City: the party walks the road to its last room, where the spot at the end
                // of it (the slot's record 65) starts the cutscene: Ashley hurries them on and Lilka points out
                // that Damzen City is to the southeast. The scene unlocks Damzen City (the flag 528) and hands
                // over to the world map (slot 0).
                if (road && !roadWarped && host.HasControl && host.Slot?.Index == 28)
                {
                    roadWarped = true;
                    host.Warp(186, 1376, -32, 784);
                    continue;
                }
                if (road && host.HasControl && host.Slot?.Index == 28 && scene.Room.Room?.Index == 186)
                {
                    // The leader stands next to the spot and presses Cross there, as a player examines it: the
                    // point 16 units ahead of it (the probe) has to be in the spot's box.
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    host.PadOverride = new FieldPad(host.Frames % 8 < 2 ? (4 + turn) & 15 : -1, false, host.Frames % 8 is 4 or 5);
                    continue;
                }
                if (road && !roadDone && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0 &&
                    saidLines.Any(text => text.Contains("To Damzen City", StringComparison.Ordinal)))
                {
                    roadDone = true;
                    foreach (string phrase in new[] { "Hang in there", "To Damzen City", "Let's hurry" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the road's cutscene did not show '{phrase}'");
                    // The scene leaves its own one-shot (101) and unlocks Damzen City (528).
                    if (host.World.Flags[101] != 1)
                        throw new InvalidOperationException($"the road's cutscene leaves flag 101 at {host.World.Flags[101]}, not 1");
                    if (host.World.Flags[528] != 1)
                        throw new InvalidOperationException($"the road's cutscene leaves flag 528 at {host.World.Flags[528]}, not 1");
                    GD.Print("BOSS_ROAD_OK: the cutscene on the road to Damzen City played: Ashley hurried the party on and Lilka pointed out that Damzen City is to the southeast");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the road to Damzen City at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                // The King's scene after the pendant: the slot's dispatcher plays it for the flag the pendant
                // scene leaves (308). The King gloating about the Guild Galad Master, Irving setting the party to
                // look for Odessa's data tablets, and the King giving them the Hovercraft.
                // The King's scene with the data tablets: the slot's dispatcher plays it when the party has the
                // three tablets (the flag 1501). The King asks how they can be read, Irving wants Sielje's
                // technology, and the King sends the party to the coal tunnel at Damzen City; the scene hands over
                // to the world map (slot 0).
                if (tablets && !tabletsDone && host.Slot?.Index == 0 && scene.Room.Room?.Index == 0)
                {
                    tabletsDone = true;
                    foreach (string phrase in new[] { "We now have all 3", "Sielje Region for analysis", "Make haste to Damzen" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the King's scene with the tablets did not show '{phrase}'");
                    if (host.World.Flags[1471] != 1)
                        throw new InvalidOperationException($"the King's scene with the tablets leaves flag 1471 at {host.World.Flags[1471]}, not 1");
                    GD.Print("BOSS_TABLETS_OK: the King's scene with the data tablets played: the party is sent to the coal tunnel at Damzen City");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the King's scene with the data tablets at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                if (king && !kingDone && host.HasControl && host.Slot?.Index == 5 && scene.Room.Room?.Index == 277 &&
                    saidLines.Any(text => text.Contains("I'm counting on you", StringComparison.Ordinal)))
                {
                    kingDone = true;
                    foreach (string phrase in new[] { "Hee, hee!", "Did you see how flustered", "I'm counting on you" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the King's scene did not show '{phrase}'");
                    // The scene sets its own one-shot (355), gives the party the Hovercraft (584) and clears the flag
                    // that says the summit is still pending (977).
                    if (host.World.Flags[355] != 1)
                        throw new InvalidOperationException($"the King's scene leaves flag 355 at {host.World.Flags[355]}, not 1");
                    if (host.World.Flags[584] != 1)
                        throw new InvalidOperationException($"the King's scene leaves flag 584 at {host.World.Flags[584]}, not 1");
                    if (host.World.Flags[977] != 0)
                        throw new InvalidOperationException($"the King's scene leaves flag 977 at {host.World.Flags[977]}, not 0");
                    GD.Print("BOSS_KING_OK: the King's scene after the pendant played: he gloated about the Guild Galad Master and gave the party the Hovercraft");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the King's scene after the pendant at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                    GetTree().Quit(0);
                    return;
                }
                if (duel && !duelDone && host.HasControl && host.Slot?.Index == 35 && scene.Room.Room?.Index == 583 &&
                    saidLines.Any(text => text.Contains("Here I go! You ARMS kids", StringComparison.Ordinal)))
                {
                    duelDone = true;
                    foreach (string phrase in new[] { "Hang on there", "Here I go! You ARMS kids", "First, we have to contact" })
                        if (!saidLines.Any(text => text.Contains(phrase, StringComparison.Ordinal)))
                            throw new InvalidOperationException($"the duel did not show '{phrase}'");
                    // The duel clears the flag that armed it (362) and leaves the one that says it has happened (492).
                    if (host.World.Flags[362] != 0)
                        throw new InvalidOperationException($"the duel leaves flag 362 at {host.World.Flags[362]}, not 0");
                    if (host.World.Flags[492] != 1)
                        throw new InvalidOperationException($"the duel leaves flag 492 at {host.World.Flags[492]}, not 1");
                    if (battles == 0)
                        throw new InvalidOperationException("the duel fought no battle");
                    GD.Print("BOSS_DUEL_OK: the duel with Ptolomea played: he called Ashley out, the party fought him and the party called Irving");
                    GD.Print($"BOSS_DUEL: the call left flag 493 at {host.World.Flags[493]}");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the duel with Ptolomea at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won");
                    GetTree().Quit(0);
                    return;
                }
                // The chapter's landing room: the shopkeeper's shop opens on the talk, the door to field 574
                // and its door to the chapter's own room 550 lead on, and the man in that room tells of Filgaia.
                if (chapterRoom && route != null && routeAt == route.Count && host.Slot?.Index == 7 && scene.Room.Room?.Index == 550 && host.HasControl)
                {
                    if (!chapterShop)
                        throw new InvalidOperationException("the shopkeeper's shop did not open");
                    if (!host.World.Actors.Any(actor => actor.Id == 77))
                        throw new InvalidOperationException("the chapter's room has no man (record 77)");
                    if (filgaiaSaid == 0)
                        throw new InvalidOperationException("the man in the chapter's room said nothing");
                    GD.Print("BOSS_CHAPTER_ROOM_OK: the chapter's landing room held the shopkeeper's shop, the two doors led on to the chapter's room and the man there told of Filgaia");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the chapter's landing room at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // The headquarters' lift: the lobby's lift door (record 6) runs the lift's own program, which puts
                // the party in the car (field 551) and asks "What floor, please?" with a menu of three options
                // ("3", "2" and "Get off"). The pick is the result the program reads: option 0 takes the party to
                // the third floor (field 563), option 1 to the second (field 552) and option 2 leaves the lift in
                // the lobby (field 550).
                if (lift && route != null && routeAt == route.Count && host.HasControl && host.Slot?.Index == 7)
                {
                    if (liftMenu == null)
                        throw new InvalidOperationException("the lift did not ask for a floor");
                    if (liftMenu != "*What floor, please? [3 / 2 / Get off]")
                        throw new InvalidOperationException($"the lift's menu says '{liftMenu}', not '*What floor, please? [3 / 2 / Get off]'");
                    if (choiceTaken < 0)
                        throw new InvalidOperationException("the lift's menu was not picked");
                    var floor = LiftFloors[choiceTaken];
                    if (scene.Room.Room?.Index != floor.Field)
                        throw new InvalidOperationException($"the lift's pick of option {choiceTaken} left the party in field {scene.Room.Room?.Index}, not {floor.Field}");
                    if (!liftTalked)
                    {
                        // The man of the floor: his talk program starts, as it does when the player talks to him.
                        liftTalked = true;
                        GD.Print($"BOSS_LIFT_TALK: the man on the floor {floor.Field}: {host.Talk(floor.Man)}");
                        continue;
                    }
                    if (liftSaid == null)
                        throw new InvalidOperationException("the man on the floor said nothing");
                    if (!liftSaid.Contains(floor.Phrase, StringComparison.Ordinal))
                        throw new InvalidOperationException($"the man on the floor says '{liftSaid}', which has no '{floor.Phrase}'");
                    GD.Print($"BOSS_LIFT_OK: the lift asked for a floor with three options, the pick of option {choiceTaken} took the party to field {floor.Field}, and the man there spoke");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the headquarters' lift at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                // With a route, its steps come first (random battles on the way do not end the check); once they are
                // done the next battle, or control, ends it.
                if (route != null && routeAt == route.Count && host.HasControl && battles == battlesAtRouteEnd && battlesAtRouteEnd >= 0 && !awaitBoss && !mainGame && !chained)
                {

                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the route's {route.Count} steps done, then control at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {battles} battle(s) won on the way");
                    GetTree().Quit(0);
                    return;
                }
                if (through && (battles > 0 || chained || OS.GetCmdlineUserArgs().Contains("--through-now")) && throughFrom < 0 && (route == null || routeAt == route.Count && battles >= battlesAtRouteEnd) && (host.HasControl || slots.Count > slotsAtBattle || battles == 0))
                {
                    // --through: past the boss, keep playing and report each slot and each grant of control.
                    throughFrom = host.Frames;
                    GD.Print($"BOSS_THROUGH: boss done at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}");
                }
                // A shop: buy one of its first goods, then leave (the screen's own controls).
                if (scene.Shop.At != Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.Closed)
                {
                    var shop = scene.Shop;
                    chapterShop = true;
                    if (host.Frames % 10 != 0) continue;
                    if (capture != null && !shopCaptured && shop.At == Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.BuyList)
                    {
                        shopCaptured = true;
                        for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var picture = GetViewport().GetTexture().GetImage();
                        if (GetViewport().UseHdr2D)
                        {
                            picture.Convert(Image.Format.Rgbaf);
                            for (int y = 0; y < picture.GetHeight(); y++)
                                for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                        }
                        picture.Convert(Image.Format.Rgba8);
                        System.IO.Directory.CreateDirectory(capture);
                        picture.SavePng(System.IO.Path.Combine(capture, "shop_buy.png"));
                    }
                    GD.Print($"BOSS_SHOP: frame {host.Frames}: {shop.At}, says \"{shop.Message}\", Gella {host.World.Gella}, listed {string.Join(",", shop.Listed)}");
                    if (shop.At is Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.BuyList && shopBought) shop.Back();
                    else if (shop.At is Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.Choose && shopBought) shop.Back();
                    else if (shop.At is Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.BuyConfirm) { shop.Confirm(); shopBought = true; }
                    else if (shop.At is Wol.Games.Wild2.Scenes.Field.ShopScreen.Stage.EquipAsk) { shop.Move(1); shop.Confirm(); }
                    else shop.Confirm();
                    continue;
                }
                // The ARM Upgrade Shop: raise the first ARM's ATP once, then leave.
                if (scene.ArmShop.At != Wol.Games.Wild2.Scenes.Field.ArmShopScreen.Stage.Closed)
                {
                    var shop = scene.ArmShop;
                    if (host.Frames % 10 != 0) continue;
                    if (capture != null && !armCaptured && shop.At == Wol.Games.Wild2.Scenes.Field.ArmShopScreen.Stage.Confirm)
                    {
                        armCaptured = true;
                        for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, "arm_shop.png"));
                    }
                    var group = host.World.PartyGroups[0].Entries[0];
                    GD.Print($"BOSS_ARM_SHOP: frame {host.Frames}: {shop.At}, says \"{shop.Message}\", Gella {host.World.Gella}, first ARM upgrades {group.Upgrades} ATP level {group.Power}");
                    if (armBought && shop.At is not (Wol.Games.Wild2.Scenes.Field.ArmShopScreen.Stage.Notice or Wol.Games.Wild2.Scenes.Field.ArmShopScreen.Stage.Farewell)) shop.Back();
                    else { if (shop.At == Wol.Games.Wild2.Scenes.Field.ArmShopScreen.Stage.Confirm) armBought = true; shop.Confirm(); }
                    continue;
                }
                // The Personal Skill Shop: buy the first skill's first level, then leave.
                if (scene.SkillShop.At != Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Closed)
                {
                    var shop = scene.SkillShop;
                    if (host.Frames % 10 != 0) continue;
                    if (capture != null && !armCaptured && shop.At == Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Confirm)
                    {
                        armCaptured = true;
                        for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, "skill_shop.png"));
                    }
                    var record = host.World.Characters[shop.At == Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Member ? 0 : shop.Member];
                    GD.Print($"BOSS_SKILL_SHOP: frame {host.Frames}: {shop.At}, says \"{shop.Message}\", PS points {record.SkillPoints}, skill 0 level {record.SkillLevel(0)}");
                    if (armBought && shop.At is not Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Notice) shop.Back();
                    else { if (shop.At is Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Confirm or Wol.Games.Wild2.Scenes.Field.SkillShopScreen.Stage.Notice) armBought = true; shop.Confirm(); }
                    continue;
                }
                // --talk-record=n: at the first control after any warp, record n's talk program starts as if the player
                // talked to it (a check of what it opens).
                if (host.HasControl && warp == null && talkRecord >= 0 && host.Frames > enteredAt + 60)
                {
                    // --clear-flags=a,b: those flags are cleared just before (a reading aid for a branch).
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--clear-flags=", StringComparison.Ordinal)) is { } clear)
                        foreach (var flag in clear["--clear-flags=".Length..].Split(',')) host.World.Flags[int.Parse(flag)] = 0;
                    // --talk-flags=n=v,...: those flags take those values just before.
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--talk-flags=", StringComparison.Ordinal)) is { } talkFlags)
                        foreach (var pair in talkFlags["--talk-flags=".Length..].Split(',')) host.World.Flags[int.Parse(pair.Split('=')[0])] = int.Parse(pair.Split('=')[1]);
                    // --talk-join=a,b: those characters join the party just before; --talk-gella=n: the Gella is n.
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--talk-join=", StringComparison.Ordinal)) is { } join)
                        foreach (var joining in join["--talk-join=".Length..].Split(",")) host.World.JoinParty(int.Parse(joining));
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--talk-ps=", StringComparison.Ordinal)) is { } points)
                        foreach (var record in host.World.Characters) record.SkillPoints = int.Parse(points["--talk-ps=".Length..]);
                    if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--talk-gella=", StringComparison.Ordinal)) is { } gella)
                        host.World.Gella = int.Parse(gella["--talk-gella=".Length..]);
                    GD.Print($"BOSS_TALK_RECORD: {talkRecord} in field {scene.Room.Room?.Index}: {host.Talk(talkRecord)}");
                    talkRecord = -1;
                    continue;
                }
                if (host.HasControl && warp != null && battles == 0)
                {
                    GD.Print($"BOSS_WARP: control at frame {host.Frames} in field {scene.Room.Room?.Index}; to field {warp[0]} at ({warp[1]}, {warp[2]}, {warp[3]})");
                    // A fifth number names a slot: that slot takes over at the field, and the leader is placed at the
                    // next control.
                    if (warp.Length > 4) { host.Enter(Wol.Games.Wild2.Events.EventSlot.Read(new Wol.Games.Wild2.Installation.RetailInstallation(content.GlobalRoot), warp[4]), warp[0]); warp = null; enteredAt = host.Frames; continue; }
                    host.Warp(warp[0], warp[1], warp[2], warp[3]);
                    warp = null;
                    continue;
                }
                // --camera-sweep=frame:p0:p1:pstep:d0:d1:dstep[:y0:y1:ystep]: at that frame, the picture under each
                // pitch, distance and yaw of the grid (a reading aid for fitting a room's camera to the footage).
                if (capture != null && cameraSweep != null && host.Frames >= cameraSweep[0])
                {
                    var cam = host.World.Camera;
                    int[] yaws = cameraSweep.Length > 9 ? Enumerable.Range(0, (cameraSweep[8] - cameraSweep[7]) / cameraSweep[9] + 1).Select(k => cameraSweep[7] + k * cameraSweep[9]).ToArray() : [cam.YawApplied];
                    for (int pitch = cameraSweep[1]; pitch <= cameraSweep[2]; pitch += cameraSweep[3])
                        for (int distance = cameraSweep[4]; distance <= cameraSweep[5]; distance += cameraSweep[6])
                            foreach (int yaw in yaws)
                            {
                                cam.PitchTarget = cam.PitchApplied = (short)pitch;
                                cam.DistanceTarget = cam.DistanceApplied = (short)distance;
                                cam.YawTarget = cam.YawApplied = (short)yaw;
                                host.Frame();
                                cam.PitchTarget = cam.PitchApplied = (short)pitch;
                                cam.DistanceTarget = cam.DistanceApplied = (short)distance;
                                cam.YawTarget = cam.YawApplied = (short)yaw;
                                scene.Camera.Apply(cam);
                                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                System.IO.Directory.CreateDirectory(capture);
                                host.Picture().SavePng(System.IO.Path.Combine(capture, $"sweep_p{pitch}_d{distance}_y{yaw}.png"));
                            }
                    GD.Print("BOSS_SWEEP_DONE");
                    GetTree().Quit(0);
                    return;
                }
                if (through && throughFrom >= 0)
                {
                    if (host.HasControl != throughControl || (host.Slot?.Index ?? -1) != throughSlot || (scene.Room.Room?.Index ?? -1) != throughField)
                    {
                        throughControl = host.HasControl; throughSlot = host.Slot?.Index ?? -1; throughField = scene.Room.Room?.Index ?? -1;
                        GD.Print($"BOSS_THROUGH: frame {host.Frames}: slot {throughSlot}, field {throughField}, {(throughControl ? "control" : "scripted")}"
                            + $"; leader ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}); last touch {host.LastTouch}; last talk {host.LastTalk?.Record}; requests {string.Join(";", host.World.EventRequests)}");
                    }
                    if (trace && host.Frames == throughFrom)
                    {
                        var c = scene.Room.Room?.Collision; var lp = host.World.Leader.Position;
                        for (int dz = -48; dz <= 48; dz += 16)
                            GD.Print("BOSS_GROUND " + dz + ": " + string.Join(" ", Enumerable.Range(-3, 7).Select(k => c?.Ground((lp.X >> 8) + 16 * k, lp.Y >> 8, (lp.Z >> 8) + dz, 64)?.ToString() ?? "-")));
                        GD.Print("BOSS_SOLIDS: " + string.Join(" ", c?.Solids.Select(b => $"({b.X},{b.Z} {b.Base}..{b.Top})") ?? []));
                    }
                    if (trace && host.Frames - throughFrom < 900 && ((host.Frames - throughFrom) % 20 == 0 || host.Frames is > 12870 and < 12910)) GD.Print($"BOSS_THROUGH_LEADER: frame {host.Frames} ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}) control {host.HasControl} air {host.World.LeaderState.Air} speed {host.Movement.Speed} facing {host.Movement.Facing} ground {scene.Room.Room?.Collision?.Ground(host.World.Leader.Position.X >> 8, host.World.Leader.Position.Y >> 8, host.World.Leader.Position.Z >> 8, 64)?.ToString() ?? "none"} mesh {scene.Room.Room?.Mesh?.Vertices.Count}");
                    if (trace && (host.Frames - throughFrom) % 600 == 300) GD.Print($"BOSS_THROUGH_CAMERA: pitch {host.World.Camera.PitchApplied}/{host.World.Camera.PitchTarget} yaw {host.World.Camera.YawApplied}/{host.World.Camera.YawTarget} distance {host.World.Camera.DistanceApplied} focus ({host.World.Camera.FocusApplied.X >> 8}, {host.World.Camera.FocusApplied.Y >> 8}, {host.World.Camera.FocusApplied.Z >> 8}) leader ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8})"); GD.Print($"BOSS_THROUGH_TASKS: frame {host.Frames}: tasks {string.Join(" ", host.World.Overlay.Tasks)}; var[0] {host.World.Variables[0]}; control blockers {host.ControlBlockers}");
                    if (capture != null && (host.Frames - throughFrom) % captureEvery == captureEvery / 2)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, $"through_{host.Frames}.png"));
                    }
                    if (host.Frames - throughFrom > throughFrames) { GD.Print("BOSS_THROUGH: frame limit"); GetTree().Quit(0); return; }
                    // The stall detector: when the run has reported nothing new for 240 frames, dump the flow state
                    // once and stop, so a hung script is read instead of spun to the frame limit. A running task's
                    // own record words count as progress, so a picture task mid-animation is not read as a stall.
                    int tasksNow = host.World.Overlay.Tasks.Count(t => t != 0);
                    int taskState = 0;
                    for (int record = 0; record < host.World.Overlay.Tasks.Length; record++)
                        if (host.World.Overlay.Tasks[record] != 0) taskState = unchecked(taskState * 31 + host.World.Overlay.RecordWords[record, 4]);
                    int cursorNow = host.Runtime.Instruction(0);
                    int statusNow = (int)host.Runtime.Status(0);
                    int pageNow = host.Messages.PageIndex;
                    // A running camera ease is progress too: its EasePosition grows every second frame and the script
                    // waits on its completion bit, so a script polling that bit is not stalled while the ease moves.
                    int easeNow = host.World.Overlay.EasePosition;
                    uint bitsNow = host.World.Overlay.Bits;
                    // An actor sequence's channels are progress too: its repeat counter grows as it walks its data and
                    // the script waits on var[0], which the sequence clears when its channels end, so a script polling
                    // var[0] is not stalled while a sequence channel still moves.
                    int seqNow = 0;
                    foreach (var seq in host.World.Overlay.Sequences) foreach (var ch in seq.Channels) seqNow = unchecked(seqNow * 31 + ch.Cursor * 257 + ch.Counter);
                    // A running camera path is progress too: its progress grows by the speed every frame and the script
                    // waits on var[0], which the path clears when the progress reaches its end, so a script polling
                    // var[0] is not stalled while the path still moves.
                    int pathNow = host.World.Overlay.CameraPathProgress;
                    // A walking step list is progress too: its item and ticks grow every tick and the script waits on its
                    // completion, so a script awaiting a step list is not stalled while the list still walks.
                    int stepRunNow = host.StepRunProgress;
                    // The leader under the pad is progress too: its position grows as it walks a route's walk, so a run
                    // that is walking the leader is not stalled while the leader still moves.
                    int leaderNow = (host.World.Leader.Position.X >> 8) * 4096 + (host.World.Leader.Position.Z >> 8);
                    // A message page still typing is progress too: its frame grows until the page is drawn, and the
                    // script waits on the window's receipt, so a script awaiting a presentation is not stalled while
                    // the page types.
                    int pageFrameNow = host.Messages.PageState is { } psNow ? psNow.Frame : -1;
                    // A window awaiting Cross is not a stall: the confirmation below presses it within 60 frames, so
                    // the detector waits that out instead of firing while a press is due. CHARACTER SELECT runs on the
                    // engine's frames and is pressed below, so a visible select is not a stall either.
                    bool pressDue = host.Messages.AwaitingButton || host.Messages.Choice >= 0 || scene.Select.Visible;
                    // A Delayed program counting a deadline is progress: the runtime tick advances toward it, so a
                    // ceremony's long waits are not a stall while the clock runs. The tick is the field's own clock.
                    long tickNow = host.Runtime.Tick;
                    if (!pressDue && host.Slot?.Index == throughSeenSlot && (scene.Room.Room?.Index ?? -1) == throughSeenField && host.HasControl == throughSeenControl
                        && ReferenceEquals(host.Messages.Message, throughSeenMessage) && tasksNow == throughSeenTasks && taskState == throughSeenState
                        && cursorNow == throughSeenCursor && statusNow == throughSeenStatus && pageNow == throughSeenPage
                        && easeNow == throughSeenEase && bitsNow == throughSeenBits && seqNow == throughSeenSeq && pageFrameNow == throughSeenPageFrame && pathNow == throughSeenPath && stepRunNow == throughSeenStepRun && leaderNow == throughSeenLeader && tickNow == throughSeenTick)
                    {
                        if (throughSeenAt < 0) throughSeenAt = host.Frames;
                        else if (host.Frames - throughSeenAt == 240) { GD.Print($"BOSS_THROUGH_STALL: frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index}; {FlowDump(host)}"); GD.Print(FlowWideDump(host)); GD.Print(FlowConditions(host, host.Slot?.Index ?? 0)); GetTree().Quit(1); return; }
                        else if (host.Frames - throughSeenAt >= 100 && (host.Frames - throughSeenAt) % 20 == 0)
                            GD.Print($"BOSS_EASE_WATCH: frame {host.Frames} easePos {host.World.Overlay.EasePosition} easeStep {host.World.Overlay.EaseStep} bits {host.World.Overlay.Bits:X8} easeCalls {Wol.Games.Wild2.Events.FieldOverlay.EaseHandlerCalls} easeStarts {Wol.Games.Wild2.Events.FieldOverlay.EaseStartCalls} seqCalls {Wol.Games.Wild2.Events.FieldOverlay.ActorSequenceHandlerCalls} tasks {string.Join(" ", host.World.Overlay.Tasks.Where(t => t != 0))}");
                    }
                    else { throughSeenAt = host.Frames; throughSeenSlot = host.Slot?.Index ?? -2; throughSeenField = scene.Room.Room?.Index ?? -2; throughSeenControl = host.HasControl; throughSeenMessage = host.Messages.Message; throughSeenTasks = tasksNow; throughSeenState = taskState; throughSeenCursor = cursorNow; throughSeenStatus = statusNow; throughSeenPage = pageNow; throughSeenEase = easeNow; throughSeenBits = bitsNow; throughSeenSeq = seqNow; throughSeenPageFrame = pageFrameNow; throughSeenPath = pathNow; throughSeenStepRun = stepRunNow; throughSeenLeader = leaderNow; throughSeenTick = tickNow; }
                    // --choice=n: the first choice window takes option n. The window can open without a talk
                    // (the headquarters' lift asks for the floor), so the talk is not required.
                    if (TakeChoice(host, ref choiceWanted, ref choiceTaken)) { awaiting = -1; continue; }
                    // The cutscenes's lines end without a button, so the through machinery's confirmation
                    // never prints them: every message the window shows is printed here as it changes.
                    if (host.Messages.Message is { } saidNow && !ReferenceEquals(saidNow, lastSaid))
                    {
                        lastSaid = saidNow;
                        CountMessage(saidNow);
                        GD.Print($"BOSS_SAY: frame {host.Frames}: {FieldControlContracts.Plain(saidNow).Replace((char)10, (char)32)}");
                    }
                    // --capture: the post-Kalivos camp, the refusal the footage's player answers the Commander with:
                    // 'I ignored your orders and took matters into my own hands.' The picture is the camp floor with
                    // that line, as the footage holds it from about 1680.5 s to 1683 s.
                    //
                    // The scene is the retail's own: slot 70's field entry dispatches on three flags and on its own
                    // mode-select ('1. From the Beginning / 2. Emergency / 3. Explosion' at +0x0164B). The flag 1023
                    // (the story's marker that Kalivos waits) and the flag 115 (slot 72 sets it at +0x027FA, just
                    // before the battle) take the explosion's block, and the flag 102 (the marker that the fight is
                    // over) picks the refusal's block over the Radar Technician's debriefing. With all three set the
                    // refusal plays: the party on the camp floor, the Commander's order, Ashley's refusal and the
                    // Commander's sentence.
                    //
                    // The picture is taken when the camera has stood still for a moment (the script's move is done)
                    // and the window's page is complete (its button mark shows).
                    if (capture != null && !campShot && host.Messages.AwaitingButton && host.Messages.Message is { } campLine
                        && FieldControlContracts.Plain(campLine).Contains("ignored your orders", StringComparison.Ordinal))
                    {
                        var cam0 = host.World.Camera;
                        if (cam0.PitchApplied == campPitch && cam0.YawApplied == campYaw && cam0.DistanceApplied == campDistance)
                        {
                            campStill++;
                            if (campStill >= 4)
                            {
                                campShot = true;
                                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                                System.IO.Directory.CreateDirectory(capture);
                                host.Picture().SavePng(System.IO.Path.Combine(capture, "post_kalivos_camp.png"));
                                GD.Print($"BOSS_CAPTURE: frame {host.Frames}: post_kalivos_camp.png the slot {host.Slot?.Index} the field {scene.Room.Room?.Index} the camera pitch {cam0.PitchApplied} yaw {cam0.YawApplied} distance {cam0.DistanceApplied} focus ({cam0.FocusApplied.X >> 8},{cam0.FocusApplied.Y >> 8},{cam0.FocusApplied.Z >> 8}) the leader ({host.World.Leader.Position.X >> 8},{host.World.Leader.Position.Y >> 8},{host.World.Leader.Position.Z >> 8})");
                            }
                        }
                        else { campStill = 0; campPitch = cam0.PitchApplied; campYaw = cam0.YawApplied; campDistance = cam0.DistanceApplied; }
                    }
                    if (host.Messages.AwaitingButton || host.Messages.Choice >= 0) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { if (host.Messages.Choice >= 0) choiceWanted = -1; GD.Print($"BOSS_THROUGH: frame {host.Frames}: message confirmed: {(host.Messages.Message is { } shownMessage ? FieldControlContracts.Plain(shownMessage).Replace("\n", " ") : "")}"); host.Messages.Press(Cross); awaiting = -1; } }
                    else awaiting = -1;
                    if (scene.NameEntry.Shown && scene.NameEntry.Entry != null)
                    {
                        if (naming < 0) naming = host.Frames;
                        else if (host.Frames - naming == 30) scene.NameEntry.Press(StartButton);
                        else if (host.Frames - naming == 60) { scene.NameEntry.Press(Cross); naming = -1; GD.Print($"BOSS_THROUGH: frame {host.Frames}: name entry accepted"); }
                    }
                    // --map-walk=x:z,T<record>,S,...,D,F<x>:<z>: with control, walk to each point (over the ground,
                    // the route check's planner), talk to a record (walk to it, face it and press Cross), press
                    // Square once (S), walk to the room's way out (D, the nearest touch record's marker) or walk
                    // on to the next field (F<x>:<z>: the point is on the way), then go on to the next step.
                    if (mapWalk != null && mapWalkAt < mapWalk.Length && host.HasControl)
                    {
                        string step = mapWalk[mapWalkAt];
                        var at = host.World.Leader.Position;
                        if (step == "T")
                        {
                            // Talk: Cross held a few frames, then the event's time.
                            host.PadOverride = new FieldPad(-1, false, mapPressed++ < 4, false);
                            if (mapPressed > 60) { mapWalkAt++; mapPressed = 0; GD.Print($"BOSS_MAP: talked at ({at.X >> 8}, {at.Z >> 8}), last talk {host.LastTalk}; flags 124 {host.World.Flags[124]} 525 {host.World.Flags[525]} 1025 {host.World.Flags[1025]}"); }
                        }
                        else if (step == "S")
                        {
                            host.PadOverride = new FieldPad(-1, false, false, Tool: mapPressed++ < 4);
                            if (mapPressed > 60) { mapWalkAt++; mapPressed = 0; GD.Print($"BOSS_MAP: searched at ({at.X >> 8}, {at.Z >> 8}), found {host.LastSearch?.ToString() ?? "-"}; flags 124 {host.World.Flags[124]} 525 {host.World.Flags[525]} 1023 {host.World.Flags[1023]} 1025 {host.World.Flags[1025]} 965 {host.World.Flags[965]}"); }
                        }
                        else
                        {
                            // The way over the ground to the point (the route check's planner), so the walk goes round
                            // the furniture as a player does; the plan is made when the point or the room changes.
                            int gx, gz;
                            int mapRecord = -1;
                            int mapTalk = 0;
                            bool mapUntilField = false;
                            if (step == "D")
                            {
                                // D: the room's way out, the nearest touch record's marker; the step ends when the
                                // door has been used and the room has changed.
                                int room = scene.Room.Room?.Index ?? -1;
                                if (mapRoom >= 0 && room != mapRoom)
                                {
                                    mapWalkAt++; mapRoom = -1; mapGoal = null; host.PadOverride = FieldPad.None;
                                    GD.Print($"BOSS_MAP: field {room} reached at frame {host.Frames}");
                                    continue;
                                }
                                if (mapRoom < 0) mapRoom = room;
                                var exits = scene.Room.Room?.Markers
                                    .Where(m => host.Slot is { } slot && m.Record < slot.Records.Length && slot.Records[m.Record] is { Trigger: Wol.Games.Wild2.Events.EventTrigger.Touch })
                                    .OrderBy(m => (m.X - (at.X >> 8)) * (m.X - (at.X >> 8)) + (m.Z - (at.Z >> 8)) * (m.Z - (at.Z >> 8)))
                                    .ToList() ?? [];
                                // The door the leader came through is not the way on: it goes back where it came
                                // from. Each room names its own doors, so the one behind is the touch record nearest
                                // the point the leader came in at.
                                var onwards = exits.OrderBy(m => (m.X - mapEntryX) * (m.X - mapEntryX) + (m.Z - mapEntryZ) * (m.Z - mapEntryZ)).Skip(1).ToList();
                                if (onwards.Count > 0) exits = onwards;
                                if (exits.Count == 0) { host.PadOverride = FieldPad.None; GD.Print($"BOSS_MAP: frame {host.Frames}: field {scene.Room.Room?.Index} has no touch record"); continue; }
                                gx = exits[0].X; gz = exits[0].Z;
                                mapRecord = exits[0].Record;
                            }
                            else if (step.StartsWith('T') && int.TryParse(step[1..], out int wanted))
                            {
                                // T<record>: the actor's place (or its marker's): the talk reaches its box.
                                mapTalk = wanted; mapRecord = wanted;
                                var actor = host.World.Actors.FirstOrDefault(a => a.Id == wanted && !ReferenceEquals(a, host.World.Leader));
                                if (actor != null) { gx = (actor.Position.X >> 8) + actor.BoxOffsetX; gz = (actor.Position.Z >> 8) + actor.BoxOffsetZ; }
                                else
                                {
                                    // The record's own place is in the room the leader stands in: the scene's own
                                    // room is the one it last drew, and the leader may already have walked into the
                                    // next one.
                                    var spot = scene.Room.Room!.Markers.FirstOrDefault(m => m.Record == wanted);
                                    if (spot.Record != wanted && mapRoom >= 0)
                                        spot = scene.Room.Room!.Markers.FirstOrDefault(m => m.Record == wanted);
                                    // The record is not in this field: there is nothing to walk to.
                                    if (spot.Record != wanted) { mapWalkAt++; mapGoal = null; host.PadOverride = FieldPad.None; GD.Print($"BOSS_MAP: record {wanted} is not in field {scene.Room.Room?.Index}"); continue; }
                                    gx = spot.X; gz = spot.Z;
                                }
                            }
                            else if (step.StartsWith('F'))
                            {
                                // F<x>:<z>: the point is on the way to a door: the walk goes on until the field changes.
                                mapUntilField = true;
                                if (mapField < 0) mapField = scene.Room.Room?.Index ?? -1;
                                var goal = step[1..].Split(':').Select(int.Parse).ToArray();
                                gx = goal[0]; gz = goal[1];
                            }
                            else
                            {
                                var goal = step.Split(':').Select(int.Parse).ToArray();
                                gx = goal[0]; gz = goal[1];
                            }
                            int field = scene.Room.Room?.Index ?? -1;
                            if (mapUntilField && field != mapField)
                            {
                                // F: the field has changed, so the door's touch area on the way has been used.
                                mapWalkAt++; mapField = -1; mapGoal = null; host.PadOverride = FieldPad.None;
                                GD.Print($"BOSS_MAP: field {field} reached at frame {host.Frames}");
                                continue;
                            }

                            if (mapGoal != (gx, gz) || mapPathField != field || (mapPath == null && host.Frames - mapPlannedAt > 120))
                            {
                                mapGoal = (gx, gz);
                                if (mapPathField != field) { mapEntryX = at.X >> 8; mapEntryZ = at.Z >> 8; }
                                mapPathField = field;
                                mapPlannedAt = host.Frames;
                                // The world map's ground is the map's terraces, which the planner does not climb: the
                                // walk there goes straight from point to point, as the map's own steps do.
                                mapPath = host.OnWorldMap ? null : Plan(scene, gx, gz, mapRecord);
                                mapPathAt = 0; mapReachedAt = -1; mapStalled = 0;
                            }
                            int lx = at.X >> 8, lz = at.Z >> 8;
                            int dx = gx - lx, dz = gz - lz;
                            bool close = dx * dx + dz * dz <= 16 * 16;
                            if (mapTalk > 0 && host.LastTalk?.Record == mapTalk)
                            {
                                mapWalkAt++; mapGoal = null; mapTalkFrom = -1; host.PadOverride = FieldPad.None;
                                GD.Print($"BOSS_MAP: talked to record {mapTalk} at frame {host.Frames} in field {field}");
                            }
                            else if (mapTalk > 0 && dx * dx + dz * dz <= 24 * 24)
                            {
                                // Face the record and press Cross, as a player does: the leader turns to it (a press
                                // steps it a little) and stands, so the talk's angle holds.
                                int turn = (host.World.Camera.YawApplied + 128) >> 8;
                                double angle = Math.Atan2(dx, dz) * 16 / Math.Tau;
                                int fieldFacing = ((int)Math.Round(angle / 2) * 2 + 16) & 15;
                                int facing = (fieldFacing + turn + 16) & 15;
                                // The leader faces the record when its own heading is within the game's tolerance
                                // (45 degrees) or it stands on the record; then Cross alone is pressed, so the
                                // leader does not step (a step at the inn's front walks it into the door's area).
                                double off = Math.Abs(Math.IEEERemainder(angle - host.Movement.Facing * Math.Tau / 16, Math.Tau));
                                bool turned = off <= Math.PI / 4 || dx * dx + dz * dz <= 16;
                                // The leader turns to the record and stands (the talk needs it in reach and facing it),
                                // and Cross is pressed while it does.
                                host.PadOverride = new FieldPad(turned ? -1 : facing, false, true);
                                if (mapTalkFrom < 0) mapTalkFrom = host.Frames;
                                // The talk press does not always take (a record whose actor stands still and out of the angle); the game talk starts the record program, as the press does.
                                if (host.Frames - mapTalkFrom > 120)
                                {
                                    bool started = host.Talk(mapTalk);
                                    GD.Print("BOSS_MAP: talking to record " + mapTalk + " at (" + lx + ", " + lz + "): the game talk says " + started);
                                    if (started) { mapWalkAt++; mapGoal = null; mapTalkFrom = -1; }
                                    else host.PadOverride = FieldPad.None;
                                }
                                else if (host.Frames % 60 == 0)
                                {
                                    var who = host.World.Actors.FirstOrDefault(a => a.Id == mapTalk && !ReferenceEquals(a, host.World.Leader));
                                    GD.Print($"BOSS_MAP: talking to record {mapTalk} at ({lx}, {at.Y >> 8}, {lz}) facing {host.Movement.Facing}/{fieldFacing} turned {turned} in field {field}"
                                        + $" oops {host.Movement.Oops} air {host.Movement.InAir} control {host.HasControl} blocked {host.Movement.Blocked} step {host.LeaderStep}"
                                        + (who is null ? " actor none" : $" actor at ({who.Position.X >> 8},{who.Position.Y >> 8},{who.Position.Z >> 8}) box {who.BoxSizeX}x{who.BoxSizeZ} offset {who.BoxOffsetX},{who.BoxOffsetZ} word1e {who.Word1E} shown {host.ActorShown(who)}"));
                                }
                            }
                            else if (close)
                            {
                                // The door's touch area has fired (or the point is reached): the step goes on, or the
                                // walk goes on to the next room's door.
                                if (step != "D") mapWalkAt++;
                                mapField = -1; mapGoal = null; host.PadOverride = FieldPad.None;
                                GD.Print($"BOSS_MAP: reached ({lx}, {at.Y >> 8}, {lz}) at frame {host.Frames} in field {field}");
                            }
                            else
                            {
                                // The pad is the screen's: a field direction d is pad d + the camera's turn.
                                int turn = (host.World.Camera.YawApplied + 128) >> 8;
                                int aimX = gx, aimZ = gz;
                                if (mapPath is { Count: > 0 })
                                {
                                    // The nearest of the next few waypoints is where the leader is; aim at the one after it.
                                    int Distance((int X, int Z) p) => Math.Max(Math.Abs(p.X - lx), Math.Abs(p.Z - lz));
                                    for (int k = mapPathAt + 1; k < Math.Min(mapPath.Count, mapPathAt + 4); k++) if (Distance(mapPath[k]) <= Distance(mapPath[mapPathAt])) mapPathAt = k;
                                    // Far from the plan (the room restarted): plan again.
                                    if (Distance(mapPath[mapPathAt]) > 48) { mapPath = null; mapGoal = null; host.PadOverride = FieldPad.None; continue; }
                                    int last = mapPath.Count - 1;
                                    if (mapPathAt > last) mapPathAt = last;
                                    // No progress for 24 frames: move on to the next waypoint (an object's box can stand
                                    // between the leader and the one it is heading for).
                                    if (lx == mapStallX && lz == mapStallZ)
                                    {
                                        if (++mapStalled >= 24)
                                        {
                                            // No progress: on to the next waypoint, or plan again from here when the
                                            // last one cannot be reached.
                                            if (mapPathAt < last) { mapPathAt++; mapReachedAt = -1; mapStalled = 0; }
                                            else { mapPath = null; mapGoal = null; mapStalled = 0; host.PadOverride = FieldPad.None; continue; }
                                        }
                                    }
                                    else { mapStallX = lx; mapStallZ = lz; mapStalled = 0; }
                                    // The waypoint reached, the walk goes on along the segment to the next one.
                                    if (Distance(mapPath[mapPathAt]) <= 4) { mapReachedAt = mapPathAt; }
                                    bool along = mapReachedAt == mapPathAt && mapPathAt < last;
                                    var aim = along ? mapPath[mapPathAt + 1] : mapPath[mapPathAt];
                                    var from = along ? mapPath[mapPathAt] : (lx, lz);
                                    aimX = aim.X; aimZ = aim.Z;
                                    double heading = Math.Atan2(aim.X - from.Item1, aim.Z - from.Item2) * 16 / Math.Tau;
                                    int direction = ((((int)Math.Round(heading / 2) * 2) + turn) % 16 + 16) & 15;
                                    // At an edge the leader stops (the "oops" state); Cross jumps it off, as a player does.
                                    host.PadOverride = new FieldPad(direction, false, host.Movement.Oops);
                                    if (host.Frames % 240 == 0) GD.Print($"BOSS_MAP: frame {host.Frames} at ({lx}, {at.Y >> 8}, {lz}) to ({gx}, {gz}) waypoint {mapPathAt}/{last} ({aimX},{aimZ}) blocked {host.Movement.Blocked} oops {host.Movement.Oops} air {host.World.LeaderState.Air} speed {host.Movement.Speed} facing {host.Movement.Facing} pad {direction} yaw {host.World.Camera.YawApplied} step {host.LeaderStep} ground {scene.Room.Room?.Collision?.Ground(lx, at.Y >> 8, lz, 64)?.ToString() ?? "-"}");
                                }
                                else
                                {
                                    // No plan over the ground: walk straight toward the point.
                                    double angle = Math.Atan2(dx, dz) * 16 / Math.Tau;
                                    int facing = (((int)Math.Round(angle / 2) * 2 + turn) % 16 + 16) & 15;
                                    host.PadOverride = new FieldPad(facing, false, false);
                                    if (host.Frames % 240 == 0) GD.Print($"BOSS_MAP: frame {host.Frames} at ({lx}, {at.Y >> 8}, {lz}) to ({gx}, {gz}) straight, blocked {host.Movement.Blocked}");
                                }
                            }
                        }
                    }
                    else if (mapWalk != null && !host.HasControl) host.PadOverride = FieldPad.None;
                    // CHARACTER SELECT runs on the engine's frames: while it shows, each step waits for one.
                    if (scene.Select.Visible) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    // The Save screen is left with Circle; CHARACTER SELECT takes --next=name (else its front card).
                    var saving = scene.SaveScreen;
                    if (saving.Visible && saveBlock >= 0 && savedTo == null && (host.Frames - throughFrom) % 20 == 19)
                    {
                        // Save, block N, Yes; the checking and working messages run on the screen's own clock.
                        string press = saving.Confirming ? "ps_cross"
                            : saving.At == Wol.Games.Wild2.Scenes.Title.StartMenu.Stage.Items ? "ps_cross"
                            : saving.At == Wol.Games.Wild2.Scenes.Title.StartMenu.Stage.Blocks ? saving.Block == saveBlock ? "ps_cross" : "ps_right"
                            : "";
                        if (press.Length > 0) saving.Press(new InputEventAction { Action = press, Pressed = true });
                        GD.Print($"BOSS_THROUGH: frame {host.Frames}: Save screen at {saving.At}, block {saving.Block + 1}, asking {saving.Confirming}; pressed {press}; says {string.Join(" / ", saving.Message)}");
                    }
                    else if (saving.Visible && (host.Frames - throughFrom) % 60 == 59)
                    {
                        GD.Print($"BOSS_THROUGH: frame {host.Frames}: Save screen ({saving.Shown}) left");
                        saving.Press(new InputEventAction { Action = "ps_circle", Pressed = true });
                    }
                    // The prologue's end: the chapter's save screen is left with Circle, the chapter ends and the game
                    // asks for the next character at CHARACTER SELECT. A run that plays one prologue ends there: the
                    // check is the prologue from its start to its end, and the next character's prologue is its own run.
                    if (!chained && scene.Select.Visible && scene.Select.Current == Wol.Games.Wild2.Scenes.Title.CharacterSelect.Phase.Choosing)
                    {
                        GD.Print($"BOSS_CONTRACTS_OK: {character} from slot {start.Slot} field {start.Field}: {battles} battle(s) won; the prologue ended at CHARACTER SELECT at frame {host.Frames} (it offers {string.Join(", ", scene.Select.Choices.Select(c => c.Character))})");
                        GetTree().Quit(0);
                        return;
                    }
                    if (scene.Select.Visible && scene.Select.Current == Wol.Games.Wild2.Scenes.Title.CharacterSelect.Phase.Choosing && (host.Frames - throughFrom) % 30 == 29)
                    {
                        string? next = chained ? chain.Peek().ToString() : OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--next=", StringComparison.Ordinal))?["--next=".Length..];
                        bool wanted = next == null || string.Equals(scene.Select.Front.Character.ToString(), next, StringComparison.OrdinalIgnoreCase);
                        GD.Print($"BOSS_THROUGH: frame {host.Frames}: CHARACTER SELECT offers {string.Join(", ", scene.Select.Choices.Select(c => c.Character))}, front {scene.Select.Front.Character}"
                            + (savedTo is int block ? $"; block {block + 1} goes on at CHARACTER SELECT: {card.Read(block)?.ResumeAtSelect}" : ""));
                        scene.Select.Press(new InputEventAction { Action = wanted ? "ps_cross" : "ps_left", Pressed = true });
                        if (chained && wanted) chosenNext = chain.Dequeue();
                    }
                    // A route that is waiting needs the frame's own work (its step's done check, which a talk
                    // needs the frame the player has no control for): the through block's work is done, so the
                    // frame goes on to the route.
                    if (route == null || routeAt >= route.Count) continue;
                }
                if (!chained && !catapult && !bridge && battles > 0 && (route == null || routeAt == route.Count && battles > battlesAtRouteEnd) && (host.HasControl || slots.Count > slotsAtBattle))
                {
                    GD.Print($"BOSS_CONTRACTS_OK: {character} from slot {start.Slot} field {start.Field}: {battles} battle(s) won, then {(host.HasControl ? "control" : "a hand-over")} at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} (slots {string.Join(" ", slots)})");
                    GetTree().Quit(0);
                    return;
                }
                if (capture != null && truckShots != null && truckShots.Contains(host.Frames))
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var pic = host.Picture();
                    double sum = 0; int dark = 0;
                    for (int y = 0; y < pic.GetHeight(); y++)
                        for (int x = 0; x < pic.GetWidth(); x++)
                        {
                            var c = pic.GetPixel(x, y);
                            sum += (c.R + c.G + c.B) / 3.0;
                            if (c.R + c.G + c.B < 0.3) dark++;
                        }
                    var fw = host.World; var cam = fw.Camera; var truck = fw.Actor(17).Position;
                    GD.Print($"TRUCK frame {host.Frames}: mean {sum / (pic.GetWidth() * pic.GetHeight()):F3} dark {dark}"
                        + $" truck ({truck.X >> 8},{truck.Y >> 8},{truck.Z >> 8})"
                        + $" camT ({cam.FocusTarget.X >> 8},{cam.FocusTarget.Y >> 8},{cam.FocusTarget.Z >> 8})"
                        + $" camA ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8})"
                        + $" yaw {cam.YawApplied}/{cam.YawTarget} dist {cam.DistanceApplied}/{cam.DistanceTarget}"
                        + $" pitch {cam.PitchApplied}/{cam.PitchTarget} fade {host.FadeColour?.Red}");
                    System.IO.Directory.CreateDirectory(capture);
                    pic.SavePng(System.IO.Path.Combine(capture, $"truck_{host.Frames:D5}.png"));
                }
                if (capture != null && captureFrame is long when && host.Frames >= when && !capturedFrame)
                {
                    capturedFrame = true;
                    for (int settle = 0; settle < 4; settle++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    System.IO.Directory.CreateDirectory(capture);
                    host.Picture().SavePng(System.IO.Path.Combine(capture, $"boss_frame{when}.png"));
                    GD.Print($"BOSS_CAPTURE: frame {host.Frames}, leader at ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8})");
                }
                // --capture-frames=a,b,c: a picture at each of the frames, each with the camera and the actors it sees.
                if (capture != null && captureFrames.Count > 0)
                {
                    foreach (long shot in captureFrames.Where(w => w <= host.Frames && capturedFrames.Add(w)).Order())
                    {
                        for (int settle = 0; settle < 4; settle++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, $"scene_frame{shot}.png"));
                        var cam = host.World.Camera;
                        GD.Print($"BOSS_SCENE: frame {host.Frames}: camera pitch {cam.PitchApplied}/{cam.PitchTarget} yaw {cam.YawApplied}/{cam.YawTarget} distance {cam.DistanceApplied}/{cam.DistanceTarget} focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}) leader ({host.World.Leader.Position.X >> 8},{host.World.Leader.Position.Y >> 8},{host.World.Leader.Position.Z >> 8}) mode {host.World.FieldMode:X} control {host.HasControl} dash {host.Movement.ScriptedDash} tasks {string.Join(" ", host.World.Overlay.Tasks.Where(t => t != 0))} actors {string.Join(" ", host.World.Actors.Select(a => $"{a.Id}@({a.Position.X >> 8},{a.Position.Y >> 8},{a.Position.Z >> 8})"))}");
                    }
                }
                if (host.HasControl && capture != null && !captured)
                {
                    captured = true;
                    for (int settle = 0; settle < 4; settle++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    System.IO.Directory.CreateDirectory(capture);
                    host.Picture().SavePng(System.IO.Path.Combine(capture, $"boss_control_field{scene.Room.Room?.Index}.png"));
                    GD.Print($"BOSS_CAPTURE: field {scene.Room.Room?.Index} at frame {host.Frames}");
                }
                if (route != null && routeAt < route.Count)
                {
                    var (kind, record) = route[routeAt];
                    // R: the rest detour (AshleyRestDetour) when the leader cannot heal and nothing cures it.
                    if (kind == 'R')
                    {
                        var resting = host.World.Characters[host.World.PartyLeaders[host.World.Scenario]];
                        bool cured = Enumerable.Range(0, Wol.Games.Wild2.Field.ItemNames.Count).Any(item => host.World.ItemCounts[item] > 0
                            && content.ItemStats.FieldUsable(item) && (content.ItemStats.Cures(item) & 8) != 0);
                        route.RemoveAt(routeAt);
                        if ((resting.Status & 8) != 0 && !cured)
                        {
                            route.InsertRange(routeAt, ParseRoute(AshleyRestDetour));
                            GD.Print($"BOSS_ROUTE: the leader is diseased with no cure at frame {host.Frames}: back to the Health Official");
                        }
                        continue;
                    }
                    var here = host.World.Leader.Position;
                    if (stepField < 0 && host.HasControl) stepField = scene.Room.Room?.Index ?? -1;
                    bool done = kind switch
                    {
                        'T' => !host.HasControl && host.LastTalk?.Record == record,
                        // C: the camera has been turned to this yaw (the step that turns it runs below).
                        'C' => cameraYaw == record,
                        // A point in a touch area that changes the room is reached when the room changes.
                        'P' or 'W' when stepField >= 0 && scene.Room.Room?.Index != stepField => true,
                        'P' or 'W' => host.HasControl && !host.Movement.InAir && Math.Abs((here.X >> 8) - record / 65536) <= 6 && Math.Abs((here.Z >> 8) - record % 65536) <= 6,
                        // Z: stand still for that many frames (slot 25's floor switches count how long the leader stands).
                        'Z' => (waitFrom < 0 ? (waitFrom = host.Frames) < 0 : false) || host.Frames - waitFrom >= record,
                        // A strike is done once its event has run: control lost and back, or 60 frames without one.
                        _ => host.ToolHits > hitsAtStep && host.LastToolHit == record && (struckAt < 0 ? (struckAt = host.Frames) < 0 : !host.HasControl ? (lostAfterStrike = true) && false : lostAfterStrike || host.Frames - struckAt >= 60),
                    };
                    if (done)
                    {
                        GD.Print($"BOSS_ROUTE: step {routeAt + 1} {kind}{record} done at frame {host.Frames} in field {scene.Room.Room?.Index}; leader ({here.X >> 8},{here.Y >> 8},{here.Z >> 8}) last touch {host.LastTouch}; gems taken {string.Join(" ", host.World.GemsTaken.Select(w => w.ToString("X8")))} flags 1016 {host.World.Flags[1016]} 966 {host.World.Flags[966]} 1867 {host.World.Flags[1867]} 309 {host.World.Flags[309]}");
                        if (trace) GD.Print($"BOSS_OBJECTS: presses {string.Join(",", host.World.Overlay.Slot25Bytes)} flag69 {host.World.Flags[69]} flag30 {host.World.Flags[30]} flag963 {host.World.Flags[963]} var11 {host.World.Variables[11]}; {string.Join(" ", host.World.Actors.Where(a => a.Id > 0).Select(a => $"{a.Id}@({a.Position.X >> 8},{a.Position.Y >> 8},{a.Position.Z >> 8}) f{a.Flags:X}"))}; solids {string.Join(" ", scene.Room.Room?.Collision?.Solids.Select(b => $"({b.X},{b.Z} {b.Base}..{b.Top})") ?? [])}");
                        GD.Print($"BOSS_ROOF: flags 110 {host.World.Flags[110]} 111 {host.World.Flags[111]} 116 {host.World.Flags[116]} 119 {host.World.Flags[119]} 127 {host.World.Flags[127]} 128 {host.World.Flags[128]} var 62 {host.World.Variables[62]}");
                        routeAt++; path = null; pathAt = 0; reachedAt = -1; struckAt = -1; lostAfterStrike = false; hitsAtStep = host.ToolHits; waitFrom = -1; stepField = -1; lining = false; cameraYaw = -1;
                        if (routeAt == route.Count)
                        {
                            battlesAtRouteEnd = battles;
                            GD.Print($"BOSS_ROUTE_DONE: frame {host.Frames}");
                        }
                    }
                }
                // --menu-tour (with --capture): at the first control, the field menu's Status and Equip screens are
                // opened and captured (a reading aid), then the check goes on.
                // --dump-skins (with --capture): the five window skins of WICON.BIN as pictures (a reading aid).
                if (OS.GetCmdlineUserArgs().Contains("--dump-skins") && capture != null && !skinsDumped)
                {
                    skinsDumped = true;
                    System.IO.Directory.CreateDirectory(capture);
                    for (int skin = 0; skin < Wol.Games.Wild2.Title.WindowSkin.Count; skin++)
                        Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.Skin(skin).Picture).SavePng(System.IO.Path.Combine(capture, $"skin_{skin}.png"));
                    // And SY0.BIN's five pictures whole, with palette 0.
                    for (int picture = 0; picture < Wol.Games.Wild2.Field.SystemPictures.Pictures; picture++)
                        Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(picture, 0, 0, 256, 256, 0)).SavePng(System.IO.Path.Combine(capture, $"sy0_{picture}.png"));
                    // The four cursors (picture 1, x 0-63, y 192) under every palette, a row of 13 a line.
                    var sheet = Image.CreateEmpty(13 * 70, 16 * 18, false, Image.Format.Rgba8);
                    sheet.Fill(new Color(1, 0, 1));
                    for (int palette = 0; palette < 208; palette++)
                    {
                        var cursors = Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(1, 0, 192, 64, 16, palette));
                        sheet.BlendRect(cursors, new Rect2I(0, 0, 64, 16), new Vector2I(palette % 13 * 70, palette / 13 * 18));
                    }
                    sheet.SavePng(System.IO.Path.Combine(capture, "cursors.png"));
                    var types = Image.CreateEmpty(4 * 20, 2 * 20, false, Image.Format.Rgba8);
                    types.Fill(new Color(1, 0, 1));
                    for (int type = 0; type < 4; type++)
                    {
                        types.BlendRect(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(0, type * 16, 240, 16, 16, 16 + type)), new Rect2I(0, 0, 16, 16), new Vector2I(type * 20, 0));
                        types.BlendRect(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(1, type * 16, 192, 16, 16, 16 + type)), new Rect2I(0, 0, 16, 16), new Vector2I(type * 20, 20));
                    }
                    types.SavePng(System.IO.Path.Combine(capture, "cursor_types.png"));
                    // The compass needle's corner of picture 2 (u 160..223, v 192..255) in palettes 16..31.
                    var needles = Image.CreateEmpty(16 * 68, 64, false, Image.Format.Rgba8);
                    needles.Fill(new Color(1, 0, 1));
                    for (int palette = 16; palette < 32; palette++)
                        needles.BlendRect(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(2, 160, 192, 64, 64, palette)), new Rect2I(0, 0, 64, 64), new Vector2I((palette - 16) * 68, 0));
                    needles.SavePng(System.IO.Path.Combine(capture, "needles.png"));
                    var each = Image.CreateEmpty(5 * 52, 52, false, Image.Format.Rgba8);
                    each.Fill(new Color(1, 0, 1));
                    for (int picture = 0; picture < 5; picture++)
                        each.BlendRect(Wol.Games.Wild2.Runtime.RetailContent.ImageOf(content.SystemPictures.Cut(picture, 176, 208, 48, 48, 28)), new Rect2I(0, 0, 48, 48), new Vector2I(picture * 52, 0));
                    each.SavePng(System.IO.Path.Combine(capture, "needle_each.png"));
                    GD.Print("BOSS_SKINS: dumped");
                }
                if (menuTour && !toured && host.HasControl && capture != null)
                {
                    toured = true;
                    var menu = scene.Menu;
                    async System.Threading.Tasks.Task Shot(string name)
                    {
                        for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var picture = GetViewport().GetTexture().GetImage();
                        if (GetViewport().UseHdr2D)
                        {
                            picture.Convert(Image.Format.Rgbaf);
                            for (int y = 0; y < picture.GetHeight(); y++)
                                for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                        }
                        picture.Convert(Image.Format.Rgba8);
                        System.IO.Directory.CreateDirectory(capture);
                        picture.SavePng(System.IO.Path.Combine(capture, name));
                    }
                    scene.OpenMenu();
                    static void To(Wol.Games.Wild2.Scenes.Field.FieldMenu menu, int command) { for (int i = 0; i < 8 && menu.Command != command; i++) menu.Move(1); }
                    await Shot("field_menu_main.png");
                    // The item screen: the executable's grid of two columns of twelve rows. The party is given some
                    // items to show it with (the item numbers are the executable's: Heal Berry, Big Berry, Mega Berry,
                    // Mini Carrot, Gimel Coin, Antidote, Medicine, Bullet Load, STR Apple, Map Scope, Moonstone, Crest).
                    foreach (int item in new[] { 0, 1, 2, 29, 47, 7, 8, 30, 34, 45, 64, 20, 130, 116 }) host.World.AddItem(item);
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.ItemsCommand); menu.Confirm();
                    await Shot("field_menu_items.png");
                    GD.Print($"BOSS_MENU_TOUR: the items {string.Join(", ", menu.Carried)}, the cursor at {menu.ItemAt}");
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands) menu.Back();
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.StatusCommand); menu.Confirm(); menu.Confirm();
                    await Shot("field_menu_status.png");
                    menu.Back(); menu.Back(); To(menu, Wol.Games.Wild2.Field.FieldMenuText.EquipCommand);
                    menu.Confirm(); menu.Confirm(); menu.Move(2); menu.Confirm();
                    await Shot("field_menu_equip.png");
                    GD.Print($"BOSS_MENU_TOUR: equip list for slot {menu.SlotAt}: {string.Join(", ", menu.Wearable)}");
                    // The item under the cursor in the list: its effect on the member's stats is written in the
                    // detail column, with the arrow that says whether the item lifts the stat or takes from it.
                    await Shot("field_menu_equip_detail.png");
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands) menu.Back();
                    // Auto: the two words at the top and then the members' grid with their three styles.
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.AutoCommand); menu.Confirm();
                    menu.Move(1);
                    await Shot("field_menu_auto.png");
                    menu.Confirm();
                    await Shot("field_menu_auto_members.png");
                    menu.Confirm();
                    await Shot("field_menu_auto_style.png");
                    GD.Print($"BOSS_MENU_TOUR: auto battle {host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.AutoSetting]}, at {menu.At}");
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands) menu.Back();
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.SystemCommand); menu.Confirm();
                    menu.Move(1); menu.Confirm(); menu.Move(1);
                    await Shot("field_menu_system.png");
                    menu.Confirm();
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands) menu.Back();
                    // Form: with Brad added, Lilka goes to the back rank, then the ranks trade places.
                    host.World.JoinParty(1);
                    string Party() => string.Join(",", Enumerable.Range(0, 6).Select(p => host.World.PartyMembers[host.World.Scenario * 6 + p]));
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.FormCommand); menu.Confirm();
                    menu.Confirm(); menu.MoveRank(1); menu.Confirm();
                    GD.Print($"BOSS_MENU_TOUR: Form Change Places 0 and 3: party {Party()}");
                    await Shot("field_menu_form.png");
                    menu.Back(); menu.Move(1); menu.Confirm();
                    GD.Print($"BOSS_MENU_TOUR: Form Change Party: party {Party()}");
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands) menu.Back();
                    To(menu, Wol.Games.Wild2.Field.FieldMenuText.SystemCommand); menu.Confirm();
                    while (menu.SystemAt != Wol.Games.Wild2.Field.FieldMenuText.ScreenLocationItem) menu.Move(1);
                    menu.Confirm();
                    foreach (var action in new[] { "ps_right", "ps_right", "ps_up", "ps_cross" }) menu.Press(new InputEventAction { Action = action, Pressed = true });
                    GD.Print($"BOSS_MENU_TOUR: ScreenLocation after right, right, up and the cross: {host.World.ScreenLocation} ({menu.At})");
                    // Controller: Decide to the circle, then Save and quit; the input map follows on the next frame.
                    for (int step = 0; step < 12 && menu.SystemAt != Wol.Games.Wild2.Field.FieldMenuText.ControllerItem; step++) menu.Move(1);
                    menu.Confirm();
                    menu.Move(Wol.Games.Wild2.Field.ControllerAssignment.Decide); menu.Confirm();
                    for (int step = 0; step < 11 && (menu.ButtonAt >= Wol.Games.Wild2.Field.ControllerAssignment.Buttons.Length || Wol.Games.Wild2.Field.ControllerAssignment.Buttons[menu.ButtonAt] != 5); step++) menu.Move(1);
                    menu.Confirm();
                    for (int step = 0; step < 12 && menu.ControllerAt != Wol.Games.Wild2.Field.ControllerAssignment.Actions + 1; step++) menu.Move(1);
                    await Shot("field_menu_controller.png");
                    menu.Confirm();
                    for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var circleKeys = string.Join("|", InputMap.ActionGetEvents("ps_cross").Select(e => e.AsText()));
                    GD.Print($"BOSS_MENU_TOUR: Controller Decide {string.Join(",", host.World.Controller)}; ps_cross now {circleKeys}; wa2_dash {string.Join("|", InputMap.ActionGetEvents("wa2_dash").Select(e => e.AsText()))}");
                    host.World.Controller[Wol.Games.Wild2.Field.ControllerAssignment.Decide * 2] = 7;
                    // WindowDesign: Type B, then Custom with the upper left corner red.
                    for (int step = 0; step < 12 && menu.SystemAt != Wol.Games.Wild2.Field.FieldMenuText.WindowDesignItem; step++) menu.Move(1);
                    menu.Confirm(); menu.Move(1);
                    for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    await Shot("field_menu_design_b.png");
                    menu.Move(-2); menu.Confirm(); menu.Confirm();
                    for (int press = 0; press < 20; press++) menu.Press(new InputEventAction { Action = "ps_right", Pressed = true });
                    for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    await Shot("field_menu_design_custom.png");
                    GD.Print($"BOSS_MENU_TOUR: WindowDesign {host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.WindowDesignSetting]} upper left red {host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.CornerSetting]}");
                    menu.Back(); menu.Back(); menu.Move(1); menu.Back();
                    // IconDesign: Type B.
                    for (int step = 0; step < 12 && menu.SystemAt != Wol.Games.Wild2.Field.FieldMenuText.IconDesignItem; step++) menu.Move(1);
                    menu.Confirm(); menu.Move(1);
                    for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    await Shot("field_menu_icon_b.png");
                    GD.Print($"BOSS_MENU_TOUR: IconDesign {host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.IconDesignSetting]}");
                    menu.Confirm();
                    GD.Print($"BOSS_MENU_TOUR: System {menu.At}, Sound shows word {menu.SettingShown(1)}, setting byte {host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.SoundSetting]}, monaural {GetNodeOrNull<Wol.Games.Wild2.Runtime.AudioSettings>("/root/AudioSettings")?.Monaural} (Master effects {AudioServer.GetBusEffectCount(0)})");
                    // Screensaver: Setting Yes through the menu; then, left idle for its time, the dominoes run until a press.
                    for (int step = 0; step < 12 && menu.SystemAt != Wol.Games.Wild2.Field.FieldMenuText.ScreensaverItem; step++) menu.Move(1);
                    menu.Confirm(); menu.Confirm(); menu.Move(1); menu.Confirm();
                    for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    await Shot("field_menu_screensaver.png");
                    int saver = host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.ScreensaverSetting];
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Closed) menu.Back();
                    host.PadOverride = FieldPad.None;
                    for (int wait = 0; wait < 120 && !host.HasControl; wait++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    host.IdleFrames = host.World.ScreensaverFrames - 2;
                    for (int wait = 0; wait < 240 && !scene.Screensaver.Running; wait++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    bool ran = scene.Screensaver.Running;
                    for (int wait = 0; wait < 200; wait++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    await Shot("screensaver.png");
                    scene._UnhandledInput(new InputEventAction { Action = "ps_cross", Pressed = true });
                    GD.Print($"BOSS_MENU_TOUR: Screensaver setting {saver}, time {host.World.ScreensaverFrames} frames, ran {ran}, stopped {!scene.Screensaver.Running}");
                    if (saver != 1 || !ran || scene.Screensaver.Running) throw new InvalidOperationException("the Screensaver did not start when idle or stop at a press");
                    host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.ScreensaverSetting] = 0;
                    // The Album (shown with flag 1001): the Kobold's card held, the list in the Album's order.
                    host.World.Flags[Wol.Games.Wild2.Field.FieldMenuText.AlbumFlag] = 1;
                    host.World.CollectCards([18 - Wol.Games.Wild2.Battle.BattleState.FirstCardUnit]);
                    for (int wait = 0; wait < 120 && !host.HasControl; wait++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    scene.OpenMenu();
                    for (int step = 0; step < 10 && menu.Command != Wol.Games.Wild2.Field.FieldMenuText.AlbumCommand; step++) menu.Move(1);
                    menu.Confirm();
                    int kobold = content.EnemyNames.AlbumOrder.ToList().IndexOf(18);
                    for (int step = 0; step < kobold; step++) menu.Move(1);
                    await Shot("field_menu_album.png");
                    GD.Print($"BOSS_MENU_TOUR: Album {menu.At}, the Kobold at {kobold + 1} of {content.EnemyNames.AlbumOrder.Count}, held {host.World.HasCard(6)}");
                    if (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Album || kobold < 0) throw new InvalidOperationException("the Album did not open on its list");
                    while (menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Closed) menu.Back();
                    // Call (shown with flag 1000): the communicator's conversation opens in the field.
                    host.World.Flags[Wol.Games.Wild2.Field.FieldMenuText.CallFlag] = 1;
                    host.World.Flags[101] = 1;  // the first conversation's story flag (its test at +0x1E: 101 set, 100 not)
                    for (int wait = 0; wait < 120 && !host.HasControl; wait++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    scene.OpenMenu();
                    for (int step = 0; step < 10 && menu.Command != Wol.Games.Wild2.Field.FieldMenuText.CallCommand; step++) menu.Move(1);
                    menu.Confirm();
                    for (int wait = 0; wait < 600 && host.Messages.Phase != Wol.Games.Wild2.Scenes.Field.MessagePhase.Open; wait++) { host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); }
                    int tallest = 0;
                    for (int wait = 0; wait < 40; wait++)
                    {
                        host.Frame(); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        foreach (var (_, h) in host.Communicator.Trace) tallest = Math.Max(tallest, h);
                    }
                    await Shot("field_call.png");
                    GD.Print($"BOSS_MENU_TOUR: Call scope shown {host.Communicator.Visible}, level {host.Communicator.Level}, tallest bar {tallest}");
                    if (!host.Communicator.Visible || host.Communicator.Level < CommunicatorView.LevelTop || tallest == 0) throw new InvalidOperationException("Call's scope did not show or leap with the words");
                    GD.Print($"BOSS_MENU_TOUR: Call: menu {menu.At}, message {host.Messages.Phase}, blockers {host.ControlBlockers}, call ended {host.World.CallEnded}, var0 {host.World.Variables[0]}");
                    if (host.Messages.Phase != Wol.Games.Wild2.Scenes.Field.MessagePhase.Open) throw new InvalidOperationException("Call did not open the communicator's conversation");
                    host.PadOverride = null;
                    continue;
                }
                if (overview && host.HasControl) host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.MotionViewSetting] = 0;
                if (autoStyle > 0 && !autoSet && host.HasControl)
                {
                    autoSet = true;
                    host.World.Settings[Wol.Games.Wild2.Events.FieldWorld.AutoSetting] = 1;
                    foreach (var record in host.World.Characters) record.AutoStyle = autoStyle;
                }
                // --menu-load (with --memory-card=DIR): at the first control the game is written to block 1, then the
                // field menu's System > Load reads it back and the field resumes from it.
                if (menuLoad && loadStep == 0 && host.HasControl)
                {
                    card.Write(0, Wol.Games.Wild2.Runtime.SavedGame.Of(host.World, host.Slot!.Index, scene.Room.Room?.Index ?? 0));
                    scene.OpenMenu();
                    for (int step = 0; step < 8 && scene.Menu.Command != Wol.Games.Wild2.Field.FieldMenuText.SystemCommand; step++) scene.Menu.Move(1);
                    scene.Menu.Confirm();
                    scene.Menu.Move(-1); scene.Menu.Confirm();
                    GD.Print($"BOSS_MENU_LOAD: saved slot {host.Slot?.Index} field {scene.Room.Room?.Index} at frame {host.Frames}; System item {scene.Menu.SystemAt} ({scene.Menu.At}), load screen {scene.LoadScreen.Visible}");
                    loadStep = 1;
                    continue;
                }
                if (loadStep == 1)
                {
                    var load = scene.LoadScreen;
                    if (load.Confirming) { load.Press(Cross); loadStep = 2; loadedAt = host.Frames; GD.Print($"BOSS_MENU_LOAD: block {load.Block + 1} confirmed"); }
                    else if (load.At == Wol.Games.Wild2.Scenes.Title.StartMenu.Stage.Blocks)
                    {
                        if (capture != null)
                        {
                            for (int settle = 0; settle < 3; settle++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            System.IO.Directory.CreateDirectory(capture);
                            host.Picture().SavePng(System.IO.Path.Combine(capture, "field_load.png"));
                        }
                        load.Press(Cross);
                    }
                    else if (!load.Visible) { GD.Print("BOSS_MENU_LOAD: the load screen closed without a game"); loadStep = 3; }
                    continue;
                }
                if (loadStep == 2 && scene.LoadScreen.Visible) continue;
                if (loadStep == 2 && host.HasControl)
                {
                    GD.Print($"BOSS_MENU_LOAD_OK: control again in slot {host.Slot?.Index} field {scene.Room.Room?.Index} at frame {host.Frames}, menu {scene.Menu.At}");
                    GD.Print($"BOSS_CONTRACTS_OK: {character}: the field menu's System > Load read block 1 back and the field resumed from it at frame {host.Frames}");
                    GetTree().Quit(0);
                    return;
                }
                // Between fights, as a player would: a leader under 60 % HP with an item that restores HP in the field
                // opens the field menu (FieldMenu) and uses it on the leader.
                if (scene.Menu.At != Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Closed)
                {
                    var menu = scene.Menu;
                    if (host.Frames % 6 != 0) continue;
                    // --capture: the item list as it first shows.
                    if (capture != null && !menuCaptured && menu.At == Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Items)
                    {
                        menuCaptured = true;
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var picture = GetViewport().GetTexture().GetImage();
                        if (GetViewport().UseHdr2D)
                        {
                            picture.Convert(Image.Format.Rgbaf);
                            for (int y = 0; y < picture.GetHeight(); y++)
                                for (int x = 0; x < picture.GetWidth(); x++) picture.SetPixel(x, y, picture.GetPixel(x, y).LinearToSrgb());
                        }
                        picture.Convert(Image.Format.Rgba8);
                        System.IO.Directory.CreateDirectory(capture);
                        picture.SavePng(System.IO.Path.Combine(capture, "field_menu_items.png"));
                    }
                    var leaderRecord = host.World.Characters[host.World.PartyLeaders[host.World.Scenario]];
                    int healing = menu.Carried.Count == 0 ? -1 : menu.Carried.ToList().FindIndex(item => content.ItemStats.FieldUsable(item) && content.ItemStats.HpEffect(item) != 0 && item != BattleState.GimelCoin);
                    // A lasting status (disease keeps HP from healing) is cured first, when an item cures it.
                    int curing = menu.Carried.Count == 0 ? -1 : menu.Carried.ToList().FindIndex(item => content.ItemStats.FieldUsable(item) && (content.ItemStats.Cures(item) & leaderRecord.Status & 0x7E) != 0);
                    if (curing >= 0) healing = curing;
                    switch (menu.At)
                    {
                        case Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Commands when leaderRecord.Hp * 10 < leaderRecord.MaxHp * 6 && menuUses < 8 && ((leaderRecord.Status & 8) == 0 || curing >= 0): menu.Confirm(); break;
                        case Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Items when healing >= 0 && leaderRecord.Hp * 10 < leaderRecord.MaxHp * 6:
                            if (menu.ItemAt != healing) menu.Move(healing > menu.ItemAt ? 1 : -1); else menu.Confirm();
                            break;
                        case Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.ItemMember when leaderRecord.Hp * 10 < leaderRecord.MaxHp * 6:
                            int hpBefore = leaderRecord.Hp;
                            menu.Confirm(); menuUses++;
                            GD.Print($"BOSS_MENU: frame {host.Frames}: used {content.ItemNames[menu.Carried.ElementAtOrDefault(menu.ItemAt)]} in the field menu, HP {hpBefore} -> {leaderRecord.Hp}/{leaderRecord.MaxHp}, status {leaderRecord.Status:X}");
                            break;
                        default: menu.Back(); break;
                    }
                    continue;
                }
                if (host.HasControl && route != null && routeAt < route.Count && menuUses < 8)
                {
                    var leaderRecord = host.World.Characters[host.World.PartyLeaders[host.World.Scenario]];
                    bool healable = Enumerable.Range(0, Wol.Games.Wild2.Field.ItemNames.Count).Any(item => host.World.ItemCounts[item] > 0 && content.ItemStats.FieldUsable(item)
                        && ((leaderRecord.Status & 8) == 0 ? content.ItemStats.HpEffect(item) != 0 && item != BattleState.GimelCoin : (content.ItemStats.Cures(item) & 8) != 0));
                    if (leaderRecord.Hp * 10 < leaderRecord.MaxHp * 6 && healable && scene.OpenMenu()) { host.PadOverride = FieldPad.None; continue; }
                }
                // --capture-every=N: with a route, a capture every N frames (the reading aid for a scene's
                // camera, whose move is watched frame by frame).
                if (capture != null && route != null && host.Frames % captureEvery == 0)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    System.IO.Directory.CreateDirectory(capture);
                    host.Picture().SavePng(System.IO.Path.Combine(capture, $"frame_{host.Frames}.png"));
                }
                // --trace-camera: the camera's own history in the common room, frame by frame (BOSS_MERIA_CAM): the
                // footage holds the room with the leader a step up the stairs, and the checkpoint's difference is
                // where the leader stands, so the path is read here.
                if (traceCamera && host.Slot?.Index == MainGameSlot && scene.Room.Room?.Index == 204)
                {
                    var cam = host.World.Camera;
                    var leader = host.World.Leader.Position;
                    if (cam.FocusApplied.X != meriaLastFocus || cam.FocusApplied.Y != meriaLastFocusY)
                    {
                        meriaLastFocus = cam.FocusApplied.X; meriaLastFocusY = cam.FocusApplied.Y;
                        GD.Print($"BOSS_MERIA_CAM: frame {host.Frames}: the leader ({leader.X >> 8},{leader.Y >> 8},{leader.Z >> 8}) the focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}) pitch {cam.PitchApplied} yaw {cam.YawApplied} distance {cam.DistanceApplied}");
                    }
                }
                // --camp-frames=N: the camp's frames while the Commander's mission message is up, one picture each
                // (BOSS_CAMP_FRAME): the footage holds the room at a moment of the briefing's camera move, so the
                // frames around the message are kept to find the one the footage holds.
                if (capture != null && campFrames > 0 && host.Slot?.Index == 70 && scene.Room.Room?.Index == 253
                    && host.Messages.Message is { } campSaid && FieldControlContracts.Plain(campSaid).Contains("3rd mission", StringComparison.Ordinal))
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    System.IO.Directory.CreateDirectory(capture);
                    host.Picture().SavePng(System.IO.Path.Combine(capture, $"camp_frame_{host.Frames}.png"));
                    var cam = host.World.Camera;
                    GD.Print($"BOSS_CAMP_FRAME: frame {host.Frames}: pitch {cam.PitchApplied} yaw {cam.YawApplied} distance {cam.DistanceApplied} focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}) leader ({host.World.Leader.Position.X >> 8},{host.World.Leader.Position.Y >> 8},{host.World.Leader.Position.Z >> 8})");
                    campFrames--;
                }
                // --capture: the town of Meria's opening (the main game's own slot 3): the bedroom the player
                // wakes in, the common room below it and the town itself, each as the footage shows it.
                if (capture != null && host.Slot?.Index == MainGameSlot)
                {
                    string? shot = null;
                    if (host.HasControl && scene.Room.Room?.Index == 207) shot = "meria_bedroom_control.png";
                    // The common room is captured on the visit the game's own code makes: the one back from
                    // the town of Meria, which the town's touch record 22 leads to (slot 3's entry 22, the
                    // common room at (112, -32, 80)), with Baker's wife in the room -- the flag 118 is set when
                    // the town is entered (slot 3 +0x024A5), and while it is clear the door from the landing
                    // runs the entry that hides her (slot 3 +0x025F3). So the picture is the leader at the
                    // entry's own place and the wife in the room, as the disc's own scripts make them.
                    else if (host.HasControl && scene.Room.Room?.Index == 204 && host.World.Flags[118] != 0
                        && (host.World.Leader.Position.X >> 8) == 112 && (host.World.Leader.Position.Z >> 8) == 80) shot = "meria_common_room.png";
                    else if (host.HasControl && scene.Room.Room?.Index == 186) shot = "meria_town_card.png";
                    else if (host.LastTalk?.Record == 89 && host.Messages.Message is { }) shot = "meria_orphans_talk.png";
                    else if (scene.Room.Room?.Index == 186 && host.Messages.AwaitingButton && host.Messages.Message is { } townLine)
                    {
                        string said = FieldControlContracts.Plain(townLine);
                        shot = MeriaSceneLines.FirstOrDefault(line => said.Contains(line.Phrase, StringComparison.Ordinal)).Name;
                    }
                    if (shot != null && meriaShots.Add(shot))
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, shot));
                        var cam = host.World.Camera;
                        GD.Print($"BOSS_CAPTURE: frame {host.Frames}: {shot} camera pitch {cam.PitchApplied}/{cam.PitchTarget} yaw {cam.YawApplied}/{cam.YawTarget} distance {cam.DistanceApplied}/{cam.DistanceTarget} focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}) leader ({host.World.Leader.Position.X >> 8},{host.World.Leader.Position.Y >> 8},{host.World.Leader.Position.Z >> 8}) facing {host.Movement.Facing}");
                    }
                    // --meria-frames=N: the common room's frames from --meria-from, one picture each (BOSS_MERIA_FRAME):
                    // the footage holds the room with the leader a step up the stairs, and the checkpoint's difference
                    // is the moment, so the frames around the entry are kept to find the one the footage holds.
                    if (capture != null && meriaFrames > 0 && host.Slot?.Index == MainGameSlot && scene.Room.Room?.Index == 204
                        && host.Frames >= meriaFrom)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var leader = host.World.Leader.Position;
                        System.IO.Directory.CreateDirectory(capture);
                        host.Picture().SavePng(System.IO.Path.Combine(capture, $"meria_frame_{host.Frames}.png"));
                        GD.Print($"BOSS_MERIA_FRAME: frame {host.Frames}: the leader ({leader.X >> 8},{leader.Y >> 8},{leader.Z >> 8})");
                        meriaFrames--;
                    }
                }
                if (host.HasControl && route != null && routeAt < route.Count)
                {
                    menuUses = 0;
                    var (kind, record) = route[routeAt];
                    if (kind is 'Z' or 'R') { host.PadOverride = FieldPad.None; continue; }
                    if (kind is 'C')
                    {
                        // The camera's turn (the L1 and R1 buttons): the roof's shot is taken where it looks.
                        host.World.Camera.YawTarget = host.World.Camera.YawApplied = (short)record;
                        cameraYaw = record;
                        GD.Print($"BOSS_CAMERA: frame {host.Frames} yaw {record}");
                        continue;
                    }
                    int tx, ty, tz;
                    bool boxed = false;
                    // An examined spot (an area with a box, no actor): the leader stands by it and presses Cross there.
                    (int X, int Z)? standOff = null;
                    if (kind is 'P' or 'W') { tx = record / 65536; tz = record % 65536; ty = host.World.Leader.Position.Y >> 8; }
                    else
                    {
                        var target = host.World.Actors.FirstOrDefault(a => a.Id == record && !ReferenceEquals(a, host.World.Leader));
                        if (kind == 'T' && target == null)
                            GD.Print($"BOSS_TALK: frame {host.Frames}: the record {record} has no actor; the room's actors are {string.Join(", ", host.World.Actors.Where(a => !ReferenceEquals(a, host.World.Leader)).Select(a => $"{a.Id} at ({a.Position.X >> 8},{a.Position.Z >> 8})"))}");
                        if (target != null)
                        {
                            (tx, ty, tz) = (target.Position.X >> 8, target.Position.Y >> 8, target.Position.Z >> 8);
                            // A talk reaches the actor's box (its record shape), which may stand off the actor: a counter's front.
                            if (kind == 'T' && target.BoxSizeX != 0) { tx += target.BoxOffsetX; tz += target.BoxOffsetZ; boxed = true; }
                        }
                        else
                        {
                            // An examined spot (an area with a box) has no actor: its marker, plus its shape's offsets.
                            var spot = scene.Room.Room!.Markers.FirstOrDefault(m => m.Record == record);
                            if (spot.Record != record) throw new InvalidOperationException($"route step {routeAt + 1}: no actor or marker of record {record} in field {scene.Room.Room?.Index}");
                            var shape = scene.Room.Room.Shape(record);
                            (tx, ty, tz) = (spot.X + shape.BoxOffsetX, spot.Y, spot.Z + shape.BoxOffsetZ);
                            // The leader stands where the point ahead of it is in the spot's box, and presses Cross there.
                            standOff = StandOff(scene, spot.X + shape.BoxOffsetX, spot.Y + shape.BoxOffsetY, spot.Z + shape.BoxOffsetZ, shape.SizeX, shape.SizeY, shape.SizeZ);
                        }
                    }
                    var at = host.World.Leader.Position;
                    double angle = Math.Atan2(tx - (at.X >> 8), tz - (at.Z >> 8)) * 16 / Math.Tau;
                    // The pad is the screen's: a field direction d is pad d + the camera's turn (LeaderMovement.FieldDirection).
                    int turn = (host.World.Camera.YawApplied + 128) >> 8;
                    int fieldFacing = ((int)Math.Round(angle / 2) * 2 + 16) & 15;
                    int facing = (fieldFacing + turn + 16) & 15;
                    if (kind == 'S')
                    {
                        // Turn (a press, which also steps) only when not already facing the target, then fire.
                        bool turned = host.Movement.Facing == fieldFacing;
                        host.PadOverride = new FieldPad(!turned && host.Frames % 60 < 2 ? facing : -1, false, false, turned && host.Frames % 60 is >= 30 and < 34);
                        if (host.Frames % 60 == 40) GD.Print($"BOSS_SHOT: frame {host.Frames} leader ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}) facing {host.Movement.Facing}/{fieldFacing} tool {host.World.Characters[host.World.PartyLeaders[host.World.Scenario]].CurrentTool} at record {record} ({tx},{ty},{tz}); last end {host.LastShotEnd}");
                        continue;
                    }
                    if (path == null)
                    {
                        // W walks straight to the point (a way too narrow for the planner's margin: field 69's log).
                        path = kind == 'W' ? [(at.X >> 8, at.Z >> 8), (tx, tz)]
                            : standOff is { } off ? FieldRouteContracts.Path(scene, new Wol.Games.Wild2.Field.RoomMarker((short)off.X, (short)ty, (short)off.Z, -1), record, null, 8, jumps: true)
                            : FieldRouteContracts.Path(scene, new Wol.Games.Wild2.Field.RoomMarker((short)tx, (short)ty, (short)tz, -1), kind is 'P' ? -1 : record, null, kind is 'P' ? 16 : 40, jumps: true);
                        GD.Print($"BOSS_PATH: field {scene.Room.Room?.Index} to record {record}: {string.Join(" ", path.Select(p => $"({p.X},{p.Z})"))}");
                    }
                    // Follow the waypoints in turn: the nearest of the next few is where the leader is; aim at the one after
                    // it. Far from them all (the room restarted after a fall), plan again.
                    int lx = at.X >> 8, lz = at.Z >> 8;
                    int Distance((int X, int Z) p) => Math.Max(Math.Abs(p.X - lx), Math.Abs(p.Z - lz));
                    for (int k = pathAt + 1; k < Math.Min(path.Count, pathAt + 4); k++) if (Distance(path[k]) <= Distance(path[pathAt])) pathAt = k;
                    if (Distance(path[pathAt]) > 48) { path = null; pathAt = 0; reachedAt = -1; continue; }
                    int last = kind is 'P' or 'W' ? path.Count - 1 : Math.Max(0, path.Count - 2);
                    if (pathAt > last) pathAt = last;
                    // At a waypoint, steer along the segment to the next (the planner's exact eighth of a turn); else to it.
                    // No progress for 24 frames: move on to the next waypoint (an object's box can stand between the
                    // leader and the one it is heading for).
                    if (lx == stallX && lz == stallZ) { if (++stalled >= 24 && pathAt < path.Count - 1) { pathAt++; reachedAt = -1; precise = false; stalled = 0; } }
                    else { stallX = lx; stallZ = lz; stalled = 0; }
                    // Stopped by a wall off a waypoint: go back to it and reach it within a unit before setting off again.
                    if (host.Movement.Blocked == LeaderBlock.Wall && reachedAt == pathAt) { reachedAt = -1; precise = true; }
                    if (Distance(path[pathAt]) <= (precise ? 1 : 4)) { reachedAt = pathAt; precise = false; }
                    bool along = reachedAt == pathAt && pathAt < last;
                    var aim = along ? path[pathAt + 1] : path[pathAt];
                    var from = along ? path[pathAt] : (lx, lz);
                    bool arrived = kind != 'P' && pathAt == last && Distance(path[last]) <= 8 || path.Count < 2;
                    double heading = Math.Atan2(aim.X - from.Item1, aim.Z - from.Item2) * 16 / Math.Tau;
                    int direction = (((int)Math.Round(heading / 2) * 2 + turn) % 16 + 16) & 15;
                    // At a boxed actor, line up with its box first (the probe ahead must land in it), then face it and talk.
                    if (arrived && boxed) lining = true;
                    if (lining) arrived = true;
                    if (lining && Math.Abs(tx - lx) > 3 && Math.Abs(tz - lz) > 12)
                    {
                        int side = tx > lx ? 4 : 12;
                        host.PadOverride = new FieldPad((side + turn + 16) & 15, false, false);
                        if (trace && host.Frames % 8 == 0) GD.Print($"BOSS_LINEUP: frame {host.Frames} leader ({lx},{lz}) box ({tx},{tz}) side {side} facing {host.Movement.Facing}");
                        continue;
                    }
                    // An examined spot: the Cross is pressed while the leader walks to the stand-off and stands
                    // there facing it; the engine's own rule (the point ahead in the spot's box) is what fires. The
                    // leader does not jump: no Cross while it is in the "oops" state.
                    bool cross = (host.Frames % 8 is 4 or 5) && !host.Movement.Oops;
                    host.PadOverride = arrived ? new FieldPad(host.Frames % 8 < 2 ? facing : -1, false, cross)
                        : new FieldPad(direction, false, host.Movement.Oops || standOff != null && cross);
                    if (host.Frames % (trace ? 4 : 240) == 0) GD.Print($"BOSS_WALK: frame {host.Frames} field {scene.Room.Room?.Index} oops {host.Movement.Oops} air {host.World.LeaderState.Air} fallout {host.World.LeaderState.FallOut} pad {host.PadOverride} facing {host.Movement.Facing} arrived {arrived} boxed {boxed} yaw {host.World.Camera.YawApplied} leader ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}) to record {record} blocked {host.Movement.Blocked}");
                    int ly = at.Y >> 8;
                    int fx = (int)Math.Round(Math.Sin(host.Movement.Facing * Math.Tau / 16)), fz = (int)Math.Round(Math.Cos(host.Movement.Facing * Math.Tau / 16));
                    if (OS.GetCmdlineUserArgs().Contains("--walk-diag") && host.Frames % 30 == 0)
                        GD.Print($"BOSS_WALKDIAG: frame {host.Frames} control {host.HasControl} blockers [{host.ControlBlockers}] pad {host.PadOverride} blocked {host.Movement.Blocked} speed {host.Movement.Speed} air {host.World.LeaderState.Air} oops {host.Movement.Oops} scripted {host.Movement.ScriptedDash} step [{host.LeaderStep}] leader ({lx},{ly},{lz}) ground {scene.Room.Room?.Collision?.Ground(lx, ly, lz, 32)?.ToString() ?? "-"} ahead4 {scene.Room.Room?.Collision?.Ground(lx + 4 * fx, ly, lz + 4 * fz, 32)?.ToString() ?? "-"} ahead8 {scene.Room.Room?.Collision?.Ground(lx + 8 * fx, ly, lz + 8 * fz, 32)?.ToString() ?? "-"} ahead16 {scene.Room.Room?.Collision?.Ground(lx + 16 * fx, ly, lz + 16 * fz, 32)?.ToString() ?? "-"} fault {host.Fault}");
                    continue;
                }
                if (host.HasControl && walk is { } to && battles == 0)
                {
                    // Walk straight toward the given point (map units), the pad's sixteen directions.
                    var at = host.World.Leader.Position;
                    // --walk=x:z:y plans a way over the ground to a point at that height (the route check's planner) and
                    // follows it; x:z alone walks straight.
                    if (walkHeight is int wanted && path == null)
                    {
                        path = FieldRouteContracts.Path(scene, new Wol.Games.Wild2.Field.RoomMarker((short)to.X, (short)wanted, (short)to.Z, -1), -1, wanted);
                        GD.Print($"BOSS_PATH: {string.Join(" ", path.Select(p => $"({p.X},{p.Z})"))}");
                    }
                    if (host.Frames % 120 == 0) GD.Print($"BOSS_WALK: frame {host.Frames} leader ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}) blocked {host.Movement.Blocked} oops {host.Movement.Oops} gems {string.Join(" ", host.World.GemsTaken.Select(w => w.ToString("X")))} 1016 {host.World.Flags[1016]} 967 {host.World.Flags[967]} requests {string.Join(";", host.World.EventRequests)} blockers {host.ControlBlockers} fault {host.Fault}");
                    var aim = to;
                    if (path != null)
                    {
                        while (pathAt < path.Count - 1 && Math.Abs(path[pathAt].X - (at.X >> 8)) <= 4 && Math.Abs(path[pathAt].Z - (at.Z >> 8)) <= 4) pathAt++;
                        aim = path[pathAt];
                    }
                    double angle = Math.Atan2(aim.X - (at.X >> 8), aim.Z - (at.Z >> 8)) * 16 / Math.Tau;
                    int direction = ((int)Math.Round(angle / 2) * 2 + 16) & 15;
                    if (aimOnly)
                    {
                        // --aim: face the point (a one-frame press) and fire, without walking.
                        host.PadOverride = new FieldPad(host.Frames % 60 < 2 ? direction : -1, false, false, host.Frames % 60 is >= 30 and < 34);
                        if (host.LastToolHit is int aimed && aimed != lastHit) { lastHit = aimed; GD.Print($"BOSS_TOOL_HIT: record {aimed} at frame {host.Frames}"); }
                        if (host.Frames % 60 == 40) GD.Print($"BOSS_SHOT: frame {host.Frames} leader ({at.X >> 8},{at.Y >> 8},{at.Z >> 8}) facing {host.Movement.Facing} last end {host.LastShotEnd}");
                        continue;
                    }
                    bool near = Math.Abs(to.X - (at.X >> 8)) <= 40 && Math.Abs(to.Z - (at.Z >> 8)) <= 40 && (walkHeight is not int level || Math.Abs((at.Y >> 8) - level) <= 32);
                    // --talk: within reach, face the point and press Cross every other frame (a press, not a hold).
                    host.PadOverride = shoot && near ? new FieldPad(host.Frames % 60 < 2 ? direction : -1, false, false, host.Frames % 60 is >= 30 and < 34)
                        : talk && near ? new FieldPad(host.Frames % 8 < 2 ? direction : -1, false, host.Frames % 8 is 4 or 5) : new FieldPad(direction, false, false);
                    if (shoot && near && host.Frames % 60 == 40) GD.Print($"BOSS_SHOT: frame {host.Frames} tool {host.World.FieldBlock78Word02} in use {host.World.FieldBlock78Word00} shot state {host.World.Shot.State} frames {host.World.Shot.Frames} facing {host.Movement.Facing}; tool {host.World.Characters[host.World.PartyLeaders[host.World.Scenario]].CurrentTool} leader {host.World.PartyLeaders[host.World.Scenario]} flag971 {host.World.Flags[971]} mode 0x{host.World.FieldMode:X} busy {host.World.FieldBlock78Word04}; last end {host.LastShotEnd}");
                    if (host.LastToolHit is int struck && struck != lastHit) { lastHit = struck; GD.Print($"BOSS_TOOL_HIT: record {struck} at frame {host.Frames}"); }
                    continue;
                }
                host.PadOverride = FieldPad.None;
                if (host.HasControl && route == null && !travel && !arrival && !villageArrival && !pillar && !duel && !flight && !king && !tablets && !road && !peddler && !damzen && !doctor && !school && !classroom && !spellbomb && !bridge && !menuLoad) throw new InvalidOperationException($"the player has control at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} before any battle");
                // --choice=n: the first choice window takes option n.
                if (TakeChoice(host, ref choiceWanted, ref choiceTaken)) { awaiting = -1; continue; }
                // A line as it opens: the checks that read the scene's own words.
                if (host.Messages.Message is { } saidLine) CountMessage(saidLine);
                if (host.Messages.AwaitingButton) { if (awaiting < 0) awaiting = host.Frames; else if (host.Frames - awaiting >= 60) { GD.Print($"BOSS_MESSAGE: frame {host.Frames}: {(host.Messages.Message is { } said ? FieldControlContracts.Plain(said).Replace((char)10, (char)32) : "")}{(host.Messages.Choice >= 0 ? $" [choice {host.Messages.Choice}]" : "")}"); host.Messages.Press(Cross); awaiting = -1; } }
                else awaiting = -1;
                if (scene.NameEntry.Shown && scene.NameEntry.Entry != null)
                {
                    if (naming < 0)
                    {
                        naming = host.Frames;
                        GD.Print($"BOSS_NAME_ENTRY: frame {host.Frames}: the name entry for {scene.NameEntry.Entry.Bank} {scene.NameEntry.Entry.Index}");
                    }
                    else if (host.Frames - naming == 30) scene.NameEntry.Press(StartButton);
                    else if (host.Frames - naming == 60) { scene.NameEntry.Press(Cross); naming = -1; }
                }
                // --capture: the name entry of the innkeeper's daughter (the main game's own slot 3). The
                // picture is taken as the entry opens, before the route's own branch takes the frame, for the
                // naming is reached with a route.
                if (capture != null && host.Slot?.Index == MainGameSlot && scene.NameEntry.Shown && scene.NameEntry.Entry != null
                    && meriaShots.Add("meria_name_entry.png"))
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    System.IO.Directory.CreateDirectory(capture);
                    host.Picture().SavePng(System.IO.Path.Combine(capture, "meria_name_entry.png"));
                    GD.Print($"BOSS_CAPTURE: frame {host.Frames}: meria_name_entry.png");
                }
            }
            if (mainGame)
            {
                GD.Print($"BOSS_MAIN_GAME: the run ended at frame {host.Frames} in slot {host.Slot?.Index}, field {scene.Room.Room?.Index} ({battles} battle(s) won; slots {string.Join(" ", slots)}); control withheld by: {host.ControlBlockers}");
                GetTree().Quit(0);
                return;
            }
            throw new InvalidOperationException($"nothing happened in {frameLimit} frames (slot {host.Slot?.Index}, field {scene.Room.Room?.Index}, {battles} battles; control withheld by: {host.ControlBlockers}; var[0..3] {host.World.Variables[0]} {host.World.Variables[1]} {host.World.Variables[2]} {host.World.Variables[3]}; bits {host.World.Overlay.Bits:X8} result {host.World.Result} cam {host.World.Camera.YawApplied}/{host.World.Camera.YawTarget} {host.World.Camera.PitchApplied}/{host.World.Camera.PitchTarget}; tasks {string.Join(" ", host.World.Overlay.Tasks.Where(t => t != 0))}; var[63] {host.World.Variables[63]}; {Watched(host)}; leader step {host.LeaderStep}; dash mode {host.World.Dash.Mode} length {host.World.Dash.Length} dir {host.World.Dash.Direction} scripted {host.Movement.ScriptedDash} blocked {host.Movement.Blocked} oops {host.Movement.Oops} speed {host.Movement.Speed}; last talk {host.LastTalk}; var[6] {host.World.Variables[6]} var[11] {host.World.Variables[11]}; actors {string.Join(" ", host.World.Actors.Select(a => $"{a.Id}@({a.Position.X >> 8},{a.Position.Y >> 8},{a.Position.Z >> 8}) a{a.Animation:X4}"))}; leader at ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8})); {FlowDump(host)}");
        }
        catch (Exception error)
        {
            GD.PrintErr("BOSS_CONTRACTS_FAILED: " + error.Message + "\n" + error.StackTrace);
            GetTree().Quit(1);
        }
    }


    /// <summary>
    /// The flow programs that are not finished, each with the instruction it is on and the ones around it: for the
    /// checks that stall.
    /// </summary>
    private static string FlowDump(FieldHost host)
    {
        var lines = new List<string>();
        for (int slot = 0; slot < host.Runtime.ProgramCount && slot < host.Script.Programs.Length; slot++)
        {
            var status = host.Runtime.Status(slot);
            if (status is FlowStatus.Idle or FlowStatus.Complete or FlowStatus.Cancelled) continue;
            int at = host.Runtime.Instruction(slot);
            var program = host.Script.Programs[slot];
            int from = Math.Max(0, at - 2);
            lines.Add($"program {slot} {status} at {at}/{program.Length} +0x{host.Script.Sites[slot][at]:X5} " + string.Join(" ", Enumerable.Range(from, Math.Min(6, program.Length - from)).Select(i => $"{i}:{program[i].Operation}({program[i].Operand})")));
        }
        var message = host.Messages.Message;
        lines.Add($"message {host.Messages.Phase} page {host.Messages.PageIndex} shown {host.Messages.PageShown} ending {message?.Text.Ending} pages {message?.Text.Pages.Length}");
        if (host.Messages.PageState is { } ps)
            lines.Add($"pageState frame {ps.Frame}/{ps.Length} drawn {ps.Drawn} advance {ps.Advance} receiptOpen {ps.ReceiptOpen} awaitingButton {host.Messages.AwaitingButton}");
        lines.Add($"leaderStepRun {host.LeaderStepRun ?? "none"}");
        var vars = string.Join(" ", Enumerable.Range(0, 32).Select(v => $"v{v}={host.World.Variables[v]}"));
        var flags = string.Join(" ", Enumerable.Range(host.World.Flags.Lowest, host.World.Flags.Highest - host.World.Flags.Lowest + 1).Where(f => host.World.Flags[f] != 0).Select(f => $"f{f}={host.World.Flags[f]}"));
        lines.Add($"world {vars} | flags {flags}");
        lines.Add($"leader ({host.World.Leader.Position.X >> 8}, {host.World.Leader.Position.Y >> 8}, {host.World.Leader.Position.Z >> 8}) control {host.HasControl} blocked {host.Movement.Blocked} air {host.World.LeaderState.Air} speed {host.Movement.Speed} facing {host.Movement.Facing} step {host.LeaderStep ?? "none"}");
        var cam = host.World.Camera;
        lines.Add($"camera bits {host.World.Overlay.Bits:X8} moving {cam.Moving()} pitch {cam.PitchApplied}/{cam.PitchTarget} yaw {cam.YawApplied}/{cam.YawTarget} dist {cam.DistanceApplied}/{cam.DistanceTarget} focus ({cam.FocusApplied.X >> 8},{cam.FocusApplied.Y >> 8},{cam.FocusApplied.Z >> 8}) result {host.World.Result} easePos {host.World.Overlay.EasePosition} easeMask {host.World.Overlay.EaseMask} easeStep {host.World.Overlay.EaseStep} easeCalls {Wol.Games.Wild2.Events.FieldOverlay.EaseHandlerCalls} easeStarts {Wol.Games.Wild2.Events.FieldOverlay.EaseStartCalls}");
        lines.Add($"sequences " + string.Join(" ; ", host.World.Overlay.Sequences.Select((s, i) => $"[{i}] actor {s.Actor} ch " + string.Join(",", s.Channels.Select(c => $"s{c.Start}/c{c.Cursor}/m{c.Mark}/n{c.Counter}")))) + $" calls {Wol.Games.Wild2.Events.FieldOverlay.ActorSequenceHandlerCalls} last {Wol.Games.Wild2.Events.FieldOverlay.ActorSequenceLast} r125 [{string.Join(" ", Wol.Games.Wild2.Events.FieldOverlay.ActorSequenceRepeat125)}]");
        lines.Add($"cameraPath progress {host.World.Overlay.CameraPathProgress} end {host.World.Overlay.CameraPathEnd} speed {host.World.Overlay.CameraPathSpeed} count {host.World.Overlay.CameraPathCount} calls {Wol.Games.Wild2.Events.FieldOverlay.CameraPathHandlerCalls} times [{string.Join(",", host.World.Overlay.CameraPathTimes.Take(host.World.Overlay.CameraPathCount))}]");
        return string.Join(" | ", lines);
    }

    /// <summary>
    /// The stalled program's instructions around the cursor with their script sites and, for a branch, whether its
    /// condition holds: the reading aid for a polling loop whose condition never becomes true.
    /// </summary>
    private static string FlowWideDump(FieldHost host)
    {
        var lines = new List<string>();
        for (int slot = 0; slot < host.Runtime.ProgramCount && slot < host.Script.Programs.Length; slot++)
        {
            var status = host.Runtime.Status(slot);
            if (status is FlowStatus.Idle or FlowStatus.Complete or FlowStatus.Cancelled) continue;
            int at = host.Runtime.Instruction(slot);
            lines.Add($"program {slot} {status} at {at} tick {host.Runtime.Tick} suspended {host.Runtime.IsSuspended(slot)} {CursorDelay(host, slot)} fault {host.Fault?.GetType().Name ?? "none"} left {host.Left}");
            var program = host.Script.Programs[slot];
            int from = Math.Max(0, at - 12);
            for (int i = from; i < Math.Min(program.Length, at + 6); i++)
            {
                var instruction = program[i];
                string condition = instruction.Operation is FlowOperation.Branch or FlowOperation.Delay && instruction.Condition is { } test
                    ? $" cond={test(host.World)}" : "";
                lines.Add($"  {i} +0x{host.Script.Sites[slot][i]:X5} {instruction.Operation}({instruction.Operand}){condition}{(i == at ? " <=" : "")}");
            }
        }
        return string.Join("\n", lines);
    }

    /// <summary>
    /// A program's delay state read by reflection off the runtime's private cursor: the owner and independent delay
    /// deadlines, the remaining delay and the sleeper-heap index. A stall dump reads it to tell a delay still counting
    /// down, one that was never scheduled, and one scheduled but not firing. The engine is a vendored binary, so the
    /// cursor's fields are not public.
    /// </summary>
    private static string CursorDelay(FieldHost host, int slot)
    {
        try
        {
            var cursors = host.Runtime.GetType().GetField("_cursors", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(host.Runtime) as Array;
            if (cursors == null || slot >= cursors.Length) return "cursor?";
            object cursor = cursors.GetValue(slot)!;
            long Read(string name) => cursor.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance) is { } f ? Convert.ToInt64(f.GetValue(cursor) ?? -1L) : -2;
            int Heap() => cursor.GetType().GetField("HeapIndex", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance) is { } h ? Convert.ToInt32(h.GetValue(cursor)) : -2;
            return $"ownerDelay {Read("OwnerDelayDeadline")} indepDelay {Read("IndependentDelayDeadline")} remain {Read("RemainingDelay")} heap {Heap()}";
        }
        catch { return "cursor?"; }
    }

    /// <summary>
    /// The branch conditions of a program's running loop, each read against the world now: the reading aid for a
    /// polling loop whose condition never becomes true, where the raw bytes do not say which variable it reads.
    /// </summary>
    private static string FlowConditions(FieldHost host, int slot)
    {
        var program = host.Script.Programs[slot];
        var lines = new List<string>();
        for (int i = 0; i < program.Length; i++)
        {
            var instruction = program[i];
            if (instruction.Operation is not (FlowOperation.Branch or FlowOperation.Delay) || instruction.Condition is not { } test) continue;
            lines.Add($"  {i} +0x{host.Script.Sites[slot][i]:X5} {instruction.Operation}({instruction.Operand}) cond={test(host.World)}");
        }
        return string.Join("\n", lines);
    }
    /// The 16-unit cell the leader stands in to examine a spot: the point ahead of it (the engine's own reach,
    /// <see cref="FieldHost.ProbeReach"/>) must lie in the spot's box. The cell whose point lands nearest the box's
    /// centre is the one that keeps working with the follower's few units of slack; among those, the one nearest the
    /// leader.
    /// </summary>
    private static (int X, int Z)? StandOff(FieldScene scene, int cx, int cy, int cz, int sizeX, int sizeY, int sizeZ)
    {
        var room = scene.Room.Room!;
        var at = scene.Host.World.Leader.Position;
        (int X, int Z)? best = null;
        int bestLevel = int.MaxValue, bestMiss = int.MaxValue, bestDistance = int.MaxValue;
        for (int ix = -3; ix <= 3; ix++)
            for (int iz = -3; iz <= 3; iz++)
            {
                // The planner's grid: whole 16 units.
                int x = (int)Math.Floor(cx / 16.0) * 16 + 16 * ix, z = (int)Math.Floor(cz / 16.0) * 16 + 16 * iz;
                // The cell must be ground the leader can stand on, at the spot's level.
                if (room.Collision?.Ground(x, cy, z, RoomCollision.MoveReach) is not int ground || Math.Abs(ground - cy) > Math.Max(sizeY, 16)) continue;
                // The leader faces the spot: the follower's own directions, halved as it turns.
                double angle = Math.Atan2(cx - x, cz - z) * 16 / Math.Tau;
                int facing = ((int)Math.Round(angle / 2) * 2 + 16) & 15;
                double turn = facing * Math.Tau / 16;
                int px = x + (int)Math.Round(FieldHost.ProbeReach * Math.Sin(turn));
                int pz = z + (int)Math.Round(FieldHost.ProbeReach * Math.Cos(turn));
                if (Math.Abs(px - cx) * 2 > sizeX || Math.Abs(pz - cz) * 2 > sizeZ) continue;
                int miss = Math.Abs(px - cx) + Math.Abs(pz - cz);
                int level = Math.Abs(ground - cy);
                int distance = Math.Max(Math.Abs(x - (at.X >> 8)), Math.Abs(z - (at.Z >> 8)));
                // The spot's own level first (a platform 16 above is another floor), then the point's place in
                // the box, then the leader's way to it.
                if (level > bestLevel || level == bestLevel && (miss > bestMiss || miss == bestMiss && distance >= bestDistance)) continue;
                best = (x, z); bestLevel = level; bestMiss = miss; bestDistance = distance;
            }
        return best;
    }
}