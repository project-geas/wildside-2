// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Runtime;
using Wol.Games.Wild2.Scenes;
using Wol.Games.Wild2.Scenes.Battle;
using Wol.Games.Wild2.Scenes.Field;

namespace Wol.Games.Wild2.Tests;

/// <summary>
/// The executable's own Equip and Form screens (the records at 0x80123BB8 and 0x80123C48, the handlers 0x80088BF4 and
/// 0x8008A4FC), which the battle's command cross opens and the field menu opens as well: the Equip screen puts an item
/// of the bag on a member, the Form screen changes the party's two ranks.
/// </summary>
public partial class MenuScreenContracts : Node
{
    private int _checks;

    public override void _Ready()
    {
        var content = GetNode<RetailContent>("/root/RetailContent");
        if (!content.Installed) { Fail(content.Failure); return; }
        try
        {
            string capture = "";
            foreach (string arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--capture=", StringComparison.Ordinal)) capture = arg["--capture=".Length..];
            var world = new FieldWorld();
            world.BeginNewGame(content.NewGame, content.Growth, content.ItemStats, content.Arms);
            Equip(content, world);
            Form(content, world);
            Status(content, world);
            Battle(content, world);
            if (capture.Length > 0)
            {
                CaptureShops(content, capture);
                return;
            }
            GD.Print($"MENU_SCREEN_CONTRACTS_OK: {_checks} checks; the Equip and Form screens put on an item and change the ranks, and the battle's cross opens them");
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
    }

    /// <summary>The Equip screen: the member, then the slot, then the item; the item goes on the member and the one
    /// taken off comes back to the bag; the weapon cannot be taken off.</summary>
    private void Equip(RetailContent content, FieldWorld world)
    {
        var screen = new EquipScreen { Name = "Equip" };
        AddChild(screen);
        screen.Setup(new WindowArt(content.Title, content.MenuSkin), content.MenuWords, content.ItemStats, content.ItemNames, content.ItemIcon, content.Face, content.Arrow, content.CommandIcon);
        screen.Open(world, 0);
        Expect(screen.At == EquipScreen.Stage.Member && screen.Member == 0, $"the Equip screen opens on the member ({screen.At}, {screen.Member})");
        // The circle reaches the command choice (0x80087914), and the cross there comes back to the member list
        // (0x800876E4); the command itself runs on the member (0x800878C0).
        screen.Back();
        Expect(screen.At == EquipScreen.Stage.Choice && screen.EquipChoice == 0,
            $"the command choice comes next ({screen.At}, {screen.EquipChoice})");
        screen.Move(1);
        Expect(screen.EquipChoice == 1, $"the choice moves to Optimize ({screen.EquipChoice})");
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Member, $"the member list comes back ({screen.At})");
        screen.Back();
        screen.Move(1);
        Expect(screen.EquipChoice == 0, $"the choice is back on Equip ({screen.EquipChoice})");
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Member, $"and the member list again ({screen.At})");
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Slot, $"the member is chosen and the slots come next ({screen.At})");
        // The gear slot (1) and an item Ashley can wear there.
        int item = Enumerable.Range(0, ItemNames.Count).First(n => content.ItemStats.Wearable(n, 0, 1));
        world.AddItem(item);
        screen.Move(1);
        Expect(screen.SlotAt == 1, $"the slot under the cursor is the gear ({screen.SlotAt})");
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Item && screen.Wearable.Contains(item) && screen.Wearable[^1] == -1,
            $"the items Ashley can wear in the gear are listed, and None is the last ({screen.Wearable.Count} entries)");
        screen.Move(screen.Wearable.Count);
        Expect(screen.WearAt == 0, $"the cursor is on the first item ({screen.WearAt})");
        screen.Confirm();
        Expect(world.Characters[0].Equipment(1) == item && world.ItemCounts[item] == 0,
            $"the item is on the member and has left the bag ({world.Characters[0].Equipment(1)})");
        // The gear can be taken off: the None row is the last of the items, and it puts the item back in the bag.
        Expect(screen.At == EquipScreen.Stage.Slot && screen.SlotAt == 1, $"the screen is back on the slots ({screen.At}, {screen.SlotAt})");
        screen.Confirm();
        screen.Move(screen.Wearable.Count - 1);
        Expect(screen.WearAt == screen.Wearable.Count - 1, $"the cursor is on None ({screen.WearAt})");
        screen.Confirm();
        Expect(world.Characters[0].Equipment(1) == -1 && world.ItemCounts[item] == 1,
            $"the gear is off the member and back in the bag ({world.Characters[0].Equipment(1)})");
        // The weapon cannot be taken off: the executable's per-slot table (0x80011F68) gives the gear and the guard
        // the None row and the weapon, the body and the head none.
        screen.Move(-1);
        Expect(screen.SlotAt == 0, $"the slot under the cursor is the weapon ({screen.SlotAt})");
        foreach (int carried in world.CarriedItems()) world.RemoveItem(carried);
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Item && screen.Wearable.Count == 0 && !screen.Wearable.Contains(-1),
            $"the weapon has no None row and nothing to wear ({screen.Wearable.Count} entries)");
        Expect(screen.CannotRemove, "the panel shows the Cannot remove word");
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Item && world.Characters[0].Equipment(0) == 112,
            $"the choice is refused and the weapon stays on the member ({world.Characters[0].Equipment(0)})");
        // The item panel's second column: the member's gear total with the item under the cursor on (the
        // executable's 0x80035434 leaves the slot under the cursor's own item out of that total), so the total is
        // the new weapon's own share of the stat and not the sum of the two weapons.
        int other = Enumerable.Range(0, ItemNames.Count).First(n => content.ItemStats.Wearable(n, 0, 0)
            && content.ItemStats.Effect(n, Wol.Games.Wild2.Field.FieldCharacter.Atp)
            != content.ItemStats.Effect(112, Wol.Games.Wild2.Field.FieldCharacter.Atp));
        world.AddItem(other);
        screen.Back();
        screen.Confirm();
        Expect(screen.At == EquipScreen.Stage.Item && screen.Wearable.Count == 1,
            $"the other weapon is in the list ({screen.Wearable.Count} entries)");
        Expect(screen.TotalWithCursor(Wol.Games.Wild2.Field.FieldCharacter.Atp)
            == world.Characters[0].DerivedStat(Wol.Games.Wild2.Field.FieldCharacter.Atp, content.ItemStats, 0, other),
            $"the total with the weapon under the cursor is the member's derived ATP with that weapon ({screen.TotalWithCursor(Wol.Games.Wild2.Field.FieldCharacter.Atp)})");
        screen.Back();
        // Optimize: the weapon with the best attack goes on the member (the executable's effect, 0x800872B0).
        foreach (int carried in world.CarriedItems()) world.RemoveItem(carried);
        int best = Enumerable.Range(0, ItemNames.Count).Where(n => content.ItemStats.Wearable(n, 0, 0))
            .OrderBy(n => content.ItemStats.Effect(n, Wol.Games.Wild2.Field.FieldCharacter.Atp)).Last();
        world.AddItem(best);
        while (screen.At != EquipScreen.Stage.Member) screen.Back();
        screen.Back();
        screen.Move(1);
        Expect(screen.EquipChoice == 1, $"the choice is on Optimize ({screen.EquipChoice})");
        screen.Confirm();
        screen.Confirm();
        Expect(world.Characters[0].Equipment(0) == best,
            $"Optimize puts on the weapon with the best attack ({world.Characters[0].Equipment(0)}, best {best})");
        // The order of the items in the list: the executable's list builder walks the party's bag (0x8011ABE8), an item
        // that is not carried yet taking the first empty slot (0x80036204), so the list stands in the order the items
        // were taken and not in the order of their numbers. Two items for the gear, taken the other way round.
        foreach (int carried in world.CarriedItems()) world.RemoveItem(carried);
        var gear = Enumerable.Range(0, ItemNames.Count).Where(n => content.ItemStats.Wearable(n, 0, 1))
            .Take(2).OrderByDescending(n => n).ToList();
        world.AddItem(gear[0]);
        world.AddItem(gear[1]);
        while (screen.At != EquipScreen.Stage.Member) screen.Back();
        screen.Back();
        screen.Move(1);
        screen.Confirm();
        screen.Confirm();
        screen.Move(1);
        screen.Confirm();
        Expect(screen.Wearable.Count >= 2 && screen.Wearable[0] == gear[0] && screen.Wearable[1] == gear[1],
            $"the items stand in the order they were taken ({string.Join(", ", screen.Wearable)})");
        // The item icons: the sheet holds the items in their own order, 21 to a row. The three "Crest Cap" pictures
        // (items 25, 26 and 27) are one and the next item's is another; with twenty to a row the third of them would
        // fall on the next item's cell.
        var pictures = content.SystemPictures;
        string Cell(int item)
        {
            var cell = new System.Text.StringBuilder();
            for (int v = 0; v < SystemPictures.ItemIconSize; v++)
                for (int u = 0; u < SystemPictures.ItemIconSize; u++)
                    cell.Append(pictures.Index(SystemPictures.ItemIconPicture,
                        item % SystemPictures.ItemIconColumns * SystemPictures.ItemIconSize + u,
                        item / SystemPictures.ItemIconColumns * SystemPictures.ItemIconSize + v));
            return cell.ToString();
        }
        Expect(Cell(25) == Cell(26) && Cell(26) == Cell(27) && Cell(27) != Cell(28),
            "the item icons stand in the sheet in their own order, 21 to a row");
    }

    /// <summary>The Form screen: Change Party trades the ranks, Change Places trades two members, and the forward rank
    /// keeps a fighter.</summary>
    private void Form(RetailContent content, FieldWorld world)
    {
        int first = world.Scenario * FieldWorld.PartySize;
        // Ashley in the front rank and Brad in the back one: Change Party trades the ranks, and it is refused when
        // the back rank has nobody who can fight.
        for (int place = 0; place < FieldWorld.PartySize; place++) world.PartyMembers[first + place] = -1;
        world.PartyMembers[first] = 0;
        world.PartyMembers[first + FieldWorld.RankSize] = 1;
        Expect(world.PartyMembers[first] == 0 && world.PartyMembers[first + FieldWorld.RankSize] == 1, $"the party is Ashley in front and Brad behind ({world.PartyMembers[first]}, {world.PartyMembers[first + FieldWorld.RankSize]})");
        var screen = new FormScreen { Name = "Form" };
        AddChild(screen);
        screen.Setup(new WindowArt(content.Title, content.MenuSkin), content.MenuWords);
        screen.Open(world);
        Expect(screen.At == FormScreen.Stage.Place && screen.Rank == 0 && screen.Column == 0,
            $"the Form screen opens on the places ({screen.At}, {screen.Rank}, {screen.Column})");
        // The left and right directions choose the rank, the up and down ones the place within it.
        screen.MoveRank(1);
        Expect(screen.Rank == 1 && screen.PlaceAt == 3, $"the cursor moves to the back rank ({screen.Rank}, {screen.PlaceAt})");
        screen.MoveRank(-1);
        Expect(screen.Rank == 0 && screen.PlaceAt == 0, $"and back to the forward rank ({screen.Rank}, {screen.PlaceAt})");
        // The circle reaches the command choice.
        screen.Back();
        Expect(screen.At == FormScreen.Stage.Choice && screen.FormChoice == 0, $"the choice comes next ({screen.At}, {screen.FormChoice})");
        screen.Move(1);
        Expect(screen.FormChoice == 1, $"the choice moves to Change Party ({screen.FormChoice})");
        // Change Party: the ranks trade places.
        screen.Confirm();
        Expect(world.PartyMembers[first] == 1 && world.PartyMembers[first + FieldWorld.RankSize] == 0,
            $"Change Party puts Brad in front and Ashley behind ({world.PartyMembers[first]}, {world.PartyMembers[first + FieldWorld.RankSize]})");
        // The screen goes back to the places (0x8008984C), so the circle reaches the choice again.
        Expect(screen.At == FormScreen.Stage.Place, $"the places come back ({screen.At})");
        screen.Back();
        Expect(screen.At == FormScreen.Stage.Choice && screen.FormChoice == 1,
            $"the choice is still Change Party ({screen.At}, {screen.FormChoice})");
        screen.Confirm();
        Expect(world.PartyMembers[first] == 0 && world.PartyMembers[first + FieldWorld.RankSize] == 1,
            "and back again");
        // Change Places: the first place and the one behind it trade.
        screen.Back();
        screen.Move(1);
        Expect(screen.FormChoice == 0, $"the choice is back on Change Places ({screen.FormChoice})");
        screen.Confirm();
        Expect(screen.At == FormScreen.Stage.Place, $"the places come next ({screen.At})");
        screen.Confirm();
        Expect(screen.At == FormScreen.Stage.Target && screen.FirstPlace == 0, $"the place that moves is chosen ({screen.At}, {screen.FirstPlace})");
        screen.MoveRank(1);
        Expect(screen.PlaceAt == 3, $"the place it moves to is chosen ({screen.PlaceAt})");
        screen.Confirm();
        Expect(world.PartyMembers[first] == 1 && world.PartyMembers[first + 3] == 0,
            $"the members of places 0 and 3 trade ({world.PartyMembers[first]}, {world.PartyMembers[first + 3]})");
        Expect(screen.At == FormScreen.Stage.Place, "and the screen goes back to the places");
        // The gate (0x80089A9C): a trade between the ranks is refused when the forward rank would keep no fighter,
        // and a trade inside one rank is always allowed.
        int brad = world.Characters[1].Hp, ashley = world.Characters[0].Hp;
        world.Characters[1].Hp = 0; world.Characters[0].Hp = 0;
        Expect(!world.SwapPlaces(0, 3), "a trade that would leave the forward rank without a fighter is refused");
        Expect(world.PartyMembers[first] == 1 && world.PartyMembers[first + 3] == 0, "and the party is unchanged");
        world.PartyMembers[first + 1] = 2;
        Expect(world.SwapPlaces(0, 1), "a trade inside one rank is allowed");
        world.Characters[1].Hp = brad; world.Characters[0].Hp = ashley;
        world.PartyMembers[first] = 1; world.PartyMembers[first + 1] = -1; world.PartyMembers[first + 3] = 0;
    }

    /// <summary>The battle's command cross opens the screens, and the battle's flags refuse them.</summary>
    /// <summary>The Status screen: five pages turned with Left/Right (Parameters, Personal Skills, Original Powers, Force Abilities, Custom Command).</summary>
    private void Status(RetailContent content, FieldWorld world)
    {
        var menu = new Wol.Games.Wild2.Scenes.Field.FieldMenu { Name = "Menu" };
        AddChild(menu);
        menu.Setup(new WindowArt(content.Title, content.MenuSkin), content.MenuWords, content.ItemStats, content.ItemNames, content.ItemIcon, content.Growth);
        menu.Pictures = content.SystemPictures;
        menu.PersonalSkills = content.PersonalSkills;
        menu.Arms = content.Arms;
        menu.Spells = content.Spells;
        menu.Actions = content.BattleActions;
        menu.Open(world);
        while (menu.Command != FieldMenuText.StatusCommand) menu.Move(1);
        menu.Confirm();
        Expect(menu.At == Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.StatusMember, $"Status opens member selection ({menu.At})");
        menu.Confirm();
        Expect(menu.At == Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.Status && menu.StatusPage == 0, $"Status opens on page 0 ({menu.At}, page {menu.StatusPage})");
        for (int p = 1; p < Wol.Games.Wild2.Scenes.Field.FieldMenu.StatusPageCount; p++)
        {
            menu.MoveRank(1);
            Expect(menu.StatusPage == p, $"Status turns to page {p} ({menu.StatusPage})");
        }
        menu.MoveRank(1);
        Expect(menu.StatusPage == 0, $"Status wraps back to page 0 ({menu.StatusPage})");
        menu.Back();
        Expect(menu.At == Wol.Games.Wild2.Scenes.Field.FieldMenu.Stage.StatusMember, $"Back returns to member selection ({menu.At})");
    }

    private void Battle(RetailContent content, FieldWorld world)
    {
        var ashley = FieldCharacter.Begin(0, content.NewGame.Levels[0], content.NewGame.EquipmentOf(0), content.NewGame.ToolsOf(0), content.Growth, content.ItemStats, () => 0);
        var party = new Combatant { Side = BattleSide.Party, Record = ashley, Name = "Ashley", Unit = 0, Character = 0 };
        var kobold = BattleUnit.Decode(content.Battle, 18);
        var state = new BattleState([party], [kobold], content.BattleActions, content.Executable, canFlee: true, (int[])content.NewGame.ItemCounts.Clone(), content.ItemStats);
        var screen = new BattleScreen { Name = "Battle", World = world };
        AddChild(screen);
        screen.Begin(content, 60, state, () => 0);
        screen.SkipOpening();
        // The battle's opening (the band the picture comes in as) is skipped: these checks are about
        // the commands, not the transition that stands before them.
        Expect(screen.ChoosingCommand, "the command cross is up");
        screen.Window.Selected = BattleWindow.EquipIcon;
        screen.Confirm();
        Expect(screen.ChoosingEquip, "the Equip command opens the Equip screen");
        // The circle reaches the command choice (0x80087914), and the circle again leaves the screen (0x80087710).
        screen.Back();
        Expect(screen.ChoosingEquip, "and the circle reaches the command choice");
        screen.Back();
        Expect(screen.ChoosingCommand, "and the circle again closes it");
        screen.Window.Selected = BattleWindow.FormIcon;
        screen.Confirm();
        Expect(screen.ChoosingForm, "the Form command opens the Form screen");
        // The circle reaches the command choice, and the circle again leaves the screen.
        screen.Back();
        Expect(screen.ChoosingForm, "and the circle reaches the command choice");
        screen.Back();
        Expect(screen.ChoosingCommand, "and the circle again closes it");
        // The battle's flags refuse the commands (the byte at gp+0x564).
        state.CommandFlags = 0x04;
        screen.Window.Selected = BattleWindow.EquipIcon;
        screen.Confirm();
        Expect(!screen.ChoosingEquip && screen.Overlay.MessageText != null, "the flag 0x04 refuses the Equip command");
        state.CommandFlags = 0x02;
        screen.Window.Selected = BattleWindow.FormIcon;
        screen.Confirm();
        Expect(!screen.ChoosingForm && screen.Overlay.MessageText != null, "the flag 0x02 refuses the Form command");
        state.CommandFlags = 0;

        // Every effect group claiming HasModel(16) must decode Model(16) cleanly without throwing.
        for (int g = 1; g <= BattleEffectData.MaxGroup; g++)
        {
            var data = content.EffectData(g);
            if (data.HasModel(16)) Expect(data.Model(16).Count > 0, $"effect group {g} model 16 decodes cleanly");
        }
        // Mystic (Lilka's Lv1 Force ability) must open the item list cleanly without recursive Confirm() overflow.
        var lilkaRec = FieldCharacter.Begin(2, content.NewGame.Levels[2], content.NewGame.EquipmentOf(2), content.NewGame.ToolsOf(2), content.Growth, content.ItemStats, () => 0);
        var lilka = new Combatant { Side = BattleSide.Party, Record = lilkaRec, Name = "Lilka", Unit = 2, Character = 2, Spells = [content.Spells[0]] };
        var mState = new BattleState([lilka], [BattleUnit.Decode(content.Battle, 18)], content.BattleActions, content.Executable, canFlee: true, (int[])content.NewGame.ItemCounts.Clone(), content.ItemStats);
        lilkaRec.Fp = 550;
        var mScreen = new BattleScreen { Name = "MysticCheck", World = world };
        AddChild(mScreen);
        mScreen.Begin(content, 60, mState, () => 0);
        mScreen.SkipOpening();
        // The battle's opening (the band the picture comes in as) is skipped: these checks are about
        // the commands, not the transition that stands before them.
        mScreen.Confirm(); // Fight
        mScreen.Move(mScreen.FightCommands.IndexOf(BattleScreen.FightChoice.Force));
        mScreen.Confirm(); // Force -> Mystic (slot 0)
        mScreen.Confirm(); // Mystic -> opens Item list without StackOverflow
        Expect(mScreen.Overlay.ListLines != null && mScreen.Overlay.ListLines.Count > 0, "Mystic opens the battle item list without stack overflow");
        mScreen.QueueFree();

        // Crest Magic Guild (SystemScreen.SpellGuild): binds and unbinds Level 1/2 Crest spells in FieldWorld.Spells.
        var guild = new SpellGuildScreen();
        guild.Setup(new WindowArt(content.Title, content.MenuSkin), content.Spells, content.MenuText);
        guild.Open(world, 1);
        Expect(guild.At == SpellGuildScreen.Stage.Spell && guild.SelectedSpell == 0, "Magic Guild opens on LV 1 spell 0 (Break)");
        guild.Confirm();
        Expect(guild.At == SpellGuildScreen.Stage.Confirm, "Magic Guild asks confirmation");
        guild.Confirm();
        Expect(world.Spells.Contains((byte)0), "Magic Guild binds Break into FieldWorld.Spells");
        guild.Confirm();
        guild.Confirm();
        Expect(!world.Spells.Contains((byte)0), "Magic Guild unbinds Break back to 0xFF");
        guild.Back();
        Expect(guild.At == SpellGuildScreen.Stage.Closed, "Magic Guild closes on Back");
    }

    private async void CaptureShops(RetailContent content, string directory)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var view = new SubViewport { Size = new Vector2I(640, 480), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(view);
            view.AddChild(new ColorRect { Color = new Color(0.08f, 0.1f, 0.14f), Size = new Vector2(640, 480) });
            var art = new WindowArt(content.Title, content.MenuSkin);
            var world = new FieldWorld();
            world.BeginNewGame(content.NewGame, content.Growth, content.ItemStats, content.Arms);
            for (int i = 0; i < content.DefaultNames.CharacterNames.Count && i < world.CharacterNames.Length; i++)
                FieldWorld.SetName(world.CharacterNames[i], content.DefaultNames.CharacterNames[i]);
            world.Gella = 5000;
            world.Characters[0].SkillPoints = 10;
            world.JoinParty(1);
            world.JoinParty(2);
            var slot1 = EventSlot.Read(new Installation.RetailInstallation(content.GlobalRoot), 1);

            async System.Threading.Tasks.Task Grab(Node2D node, string name)
            {
                node.QueueRedraw();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                string path = System.IO.Path.Combine(directory, name + ".png");
                view.GetTexture().GetImage().SavePng(path);
                GD.Print($"MENU_CAPTURE_OK: {path}");
                node.QueueFree();
            }

            var shop = new ShopScreen();
            shop.Setup(art, content.MenuWords, content.MenuText, content.ItemStats, content.ItemNames, content.ItemIcon);
            view.AddChild(shop);
            shop.Open(world, ItemShop.Read(slot1.Image.Span, EventSlot.Base, 0x3CE4, 0x3ED0));
            shop.Confirm();
            await Grab(shop, "shop_buy");

            var arm = new ArmShopScreen();
            arm.Setup(art, content.MenuWords, content.MenuText, content.Arms);
            view.AddChild(arm);
            arm.Open(world, ArmShop.Read(slot1.Image.Span, EventSlot.Base, 0x4C8C, content.ArmUpgradeCosts));
            arm.Confirm();
            await Grab(arm, "arm_shop");

            var skill = new SkillShopScreen();
            skill.Setup(art, content.MenuWords, content.MenuText, content.PersonalSkills);
            view.AddChild(skill);
            skill.Open(world, ShopLines.Read(slot1.Image.Span, EventSlot.Base, 0x3FC0, SkillShopScreen.LineCount));
            skill.Confirm();
            await Grab(skill, "skill_shop");

            var guild = new SpellGuildScreen();
            guild.Setup(art, content.Spells, content.MenuText);
            view.AddChild(guild);
            guild.Open(world, 1);
            await Grab(guild, "spell_guild");

            // Equip screen with retail item description in HelpArea.
            var equip = new EquipScreen { Scale = new Vector2(2, 2) };
            equip.Setup(art, content.MenuWords, content.ItemStats, content.ItemNames, content.ItemIcon, content.Face, content.Arrow, content.CommandIcon);
            view.AddChild(equip);
            equip.Open(world, 0);
            equip.Confirm(); // Slot stage on Ashley's weapon (Bayonet)
            await Grab(equip, "equip_screen");

            // FieldMenu captures: Status Page 2 (Brad ARMs), Status Page 3 (Force help), Auto checkboxes, and Items ailment tags.
            world.Characters[1].Status = 0x0008; // Disease on Brad
            world.Characters[2].Status = 0x0004; // Poison on Lilka
            world.AddItem(0); // Heal Berry
            var menu = new FieldMenu();
            menu.Setup(art, content.MenuWords, content.ItemStats, content.ItemNames, content.ItemIcon, content.Growth);
            menu.Pictures = content.SystemPictures;
            menu.PersonalSkills = content.PersonalSkills;
            menu.Arms = content.Arms;
            menu.Spells = content.Spells;
            menu.Actions = content.BattleActions;
            view.AddChild(menu);

            async System.Threading.Tasks.Task GrabKeep(string name)
            {
                menu.QueueRedraw();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                string path = System.IO.Path.Combine(directory, name + ".png");
                view.GetTexture().GetImage().SavePng(path);
                GD.Print($"MENU_CAPTURE_OK: {path}");
            }

            menu.Open(world);
            while (menu.Command != FieldMenuText.StatusCommand) menu.Move(1);
            menu.Confirm(); // StatusMember
            menu.Move(1);   // Brad
            menu.Confirm(); // Status Page 0
            menu.MoveRank(1); // Page 1 (Personal Skills)
            menu.MoveRank(1); // Page 2 (Original Powers: Brad ARMs)
            await GrabKeep("status_brad_arms");
            menu.MoveRank(1); // Page 3 (Force Abilities + retail help)
            await GrabKeep("status_force");
            menu.Back(); // StatusMember
            menu.Back(); // Commands

            while (menu.Command != FieldMenuText.AutoCommand) menu.Move(1);
            menu.Confirm(); // Auto
            await GrabKeep("menu_auto");
            menu.Back(); // Commands

            while (menu.Command != 0) menu.Move(1);
            menu.Confirm(); // Items
            menu.Confirm(); // ItemMember (Heal Berry -> shows DIS/PSN ailment tags)
            await GrabKeep("menu_items_ailment");
            menu.QueueFree();
            view.QueueFree();

            // 3-member Disc 1 battle captures: battle item list with icons & scroll, multi-target arrows, and 3-column action HUD + green heal number.
            foreach (int it in new[] { 0, 1, 2, 4, 5, 6, 7 }) world.AddItem(it); // 7 usable battle items -> tests 5-row scroll & SY0.BIN icons
            for (int sp = 0; sp < 8; sp++) world.Spells[sp] = (byte)sp;
            world.Characters[0].Hp = 60; // damaged Ashley (white HP)
            world.Characters[1].Hp = 25; // low-HP Brad (red HP) + Disease
            world.Characters[2].Hp = 60; // full-HP Lilka (gold HP) + Poison
            var aoeSpell = Enumerable.Range(0, 32).Select(i => content.Spells[i]).First(s => s.IsMultiTarget && s.OnEnemy);
            var party = new[]
            {
                new Combatant { Side = BattleSide.Party, Record = world.Characters[0], Name = "Ashley", Unit = 0, Character = 0 },
                new Combatant { Side = BattleSide.Party, Record = world.Characters[1], Name = "Brad", Unit = 1, Character = 1 },
                new Combatant { Side = BattleSide.Party, Record = world.Characters[2], Name = "Lilka", Unit = 2, Character = 2, Spells = new[] { aoeSpell }.Concat(Enumerable.Range(0, 7).Select(i => content.Spells[i])).ToList() },
            };
            var enemies = new[] { BattleUnit.Decode(content.Battle, 18), BattleUnit.Decode(content.Battle, 18) };
            var state = new BattleState(party, enemies, content.BattleActions, content.Executable, canFlee: true, world.ItemCounts, content.ItemStats);
            var battle = new BattleScreen { Name = "BattleCapture", World = world };
            AddChild(battle);
            battle.Begin(content, 60, state, () => 0);
            battle.SkipOpening();
        // The battle's opening (the band the picture comes in as) is skipped: these checks are about
        // the commands, not the transition that stands before them.
            world.Characters[2].Fp = 800;

            async System.Threading.Tasks.Task GrabMain(string name)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                string path = System.IO.Path.Combine(directory, name + ".png");
                GetViewport().GetTexture().GetImage().SavePng(path);
                GD.Print($"MENU_CAPTURE_OK: {path}");
            }

            // 1) Ashley opens Item list (5-row scroll + decoded SY0.BIN item icons)
            battle.Confirm(); // Fight
            int itemRow = battle.FightCommands.IndexOf(BattleScreen.FightChoice.Items);
            battle.Move(itemRow);
            battle.Confirm(); // Item list
            await GrabMain("battle_3party_items");

            // Ashley uses Heal Berry (index 0) on Brad (index 1, 25/95 HP) -> advances to Brad
            battle.Confirm(); // Heal Berry
            battle.Move(1);   // Brad
            battle.Confirm(); // Target Brad
            // Brad defends -> advances to Lilka
            battle.Confirm(); // Fight
            battle.Move(battle.FightCommands.IndexOf(BattleScreen.FightChoice.Defend));
            battle.Confirm(); // Defend
            // 2) Lilka selects an AoE Crest spell -> multi-target All Enemies + 2 bobbing green arrows
            battle.Confirm(); // Fight
            battle.Move(battle.FightCommands.IndexOf(BattleScreen.FightChoice.Powers));
            battle.Confirm(); // Magic list
            battle.Confirm(); // First spell (AoE) -> multi-target All Enemies
            await GrabMain("battle_3party_aoe");

            // 3) Confirm to start action phase -> capture 3-column translucent dark action HUD + green healing number
            battle.Confirm();
            for (int f = 0; f < 30; f++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await GrabMain("battle_3party_action");
            battle.QueueFree();

            GD.Print($"MENU_SCREEN_CONTRACTS_OK: {_checks} checks; captured 12 menu/shop/battle screens");
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
    }

    private void Expect(bool condition, string what)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(what);
    }

    private void Fail(string message)
    {
        GD.PrintErr("MENU_SCREEN_CONTRACTS_FAILED: " + message);
        GetTree().Quit(1);
    }
}
