// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using Godot;
using Wol.Games.Wild2.Battle;
using Wol.Games.Wild2.Field;
using Wol.Games.Wild2.Formats;
using Wol.Games.Wild2.Installation;
using Wol.Games.Wild2.Sound;
using Wol.Games.Wild2.Title;

namespace Wol.Games.Wild2.Runtime;

/// <summary>
/// The installation made from the player's own discs. Without a verified installation nothing from Wild Arms 2 is
/// available and the game stays on its installer screen. <c>--install-root=DIR</c> selects another installation.
/// </summary>
public partial class RetailContent : Node
{
    // Register the separately compiled engine before Godot creates its autoloads.
    static RetailContent() => Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(Wol.Engine.SceneManager).Assembly);

    public const string DefaultRoot = "user://wild-arms-2";

    public string Root { get; private set; } = DefaultRoot;
    public string GlobalRoot => ProjectSettings.GlobalizePath(Root);

    /// <summary>Empty when a complete installation is present; otherwise the reason the game cannot start.</summary>
    public string Failure { get; private set; } = "";
    public bool Installed => Failure.Length == 0;

    public override void _Ready()
    {
        foreach (string argument in OS.GetCmdlineUserArgs())
            if (argument.StartsWith("--install-root=", StringComparison.Ordinal)) Root = argument["--install-root=".Length..];
        Reload();
    }

    public void Reload()
    {
        Failure = new RetailInstallation(GlobalRoot).Check();
        _title = null;
        _menuSkin = null;
        _menuText = null;
        _titleSound = null;
        _characters = null;
        _stageMap?.Dispose();
        _stageMap = null;
        _worldMap?.Dispose();
        _worldMap = null;
        _rooms.Clear();
        _characterSelect = null;
        _prologues = null;
        _defaultNames = null;
        _systemPictures = null;
        _formations = null;
        _enemyNames = null;
    }

    /// <summary>The path of <paramref name="file"/> on the installed disc 1: the one path every installed file is read through.</summary>
    /// <summary>The XA stream file <paramref name="n"/> (IXA/E00.IXA to E15.IXA), raw 2352-byte sectors.</summary>
    public string StreamFile(int n) => DiscFile($"IXA/E{n:00}.IXA");

    /// <summary>Resolves a movie path (e.g. STR/WA2OP1.STR on disc 1, STR/WA2OP2.STR / WA2IM2.STR / WA2ED2.STR on disc 2).</summary>
    public string MovieFile(string relativePath)
    {
        var install = new RetailInstallation(GlobalRoot);
        string first = System.IO.Path.Combine(install.DiscPath(RetailDiscs.First), relativePath);
        return System.IO.File.Exists(first) ? first : System.IO.Path.Combine(install.DiscPath(RetailDiscs.Second), relativePath);
    }

    private string DiscFile(string file) => System.IO.Path.Combine(new RetailInstallation(GlobalRoot).DiscPath(RetailDiscs.First), file);

    private TitleArt? _title;

    /// <summary>The title screen's pictures, decoded from the installed disc 1 the first time they are asked for.</summary>
    public TitleArt Title => _title ??= TitleArt.Decode(System.IO.File.ReadAllBytes(DiscFile(TitleArt.File)));

    private WindowSkin? _menuSkin;
    private MenuText? _menuText;

    /// <summary>The start menu's window skin, decoded from the installed WICON.BIN on first use.</summary>
    public WindowSkin MenuSkin => _menuSkin ??= Skin(WindowSkin.StartMenu);

    /// <summary>Window skin <paramref name="skin"/> (0–4) of the installed WICON.BIN, decoded on first use.</summary>
    public WindowSkin Skin(int skin) => _skins[skin] ??= WindowSkin.Decode(_wicon ??= System.IO.File.ReadAllBytes(DiscFile(WindowSkin.File)), skin);
    private readonly WindowSkin?[] _skins = new WindowSkin?[WindowSkin.Count];
    private byte[]? _wicon;

    /// <summary>The start menu's words, read from the installed WILDARM2.EXE on first use.</summary>
    public MenuText MenuText => _menuText ??= MenuText.Decode(System.IO.File.ReadAllBytes(DiscFile(MenuText.File)));

    private CharacterRecord?[]? _characters;
    private StageMap? _stageMap;
    private WorldMap? _worldMap;
    private readonly Dictionary<int, FieldRoom> _rooms = new();

    private SoundImage? _titleSound, _residentSound;
    private byte[]? _executable;

    /// <summary>The installed WILDARM2.EXE, the game's executable (its tables, and the sound driver that runs in the
    /// engine's audio sandbox), read on first use.</summary>
    public byte[] Executable => _executable ??= System.IO.File.ReadAllBytes(DiscFile(StageMap.ExecutableFile));

    private LogoArt? _logos;

    /// <summary>The three company logos shown before the title screen (<c>SCUS_944.84</c>), decoded on first use.</summary>
    public LogoArt Logos => _logos ??= LogoArt.Decode(System.IO.File.ReadAllBytes(DiscFile(LogoArt.File)));

    /// <summary>The title's sound image (SYS/TIT.BIN): the title theme, its bank and the menu's sound effects.</summary>
    public SoundImage TitleSound => _titleSound ??= SoundImage.Decode(System.IO.File.ReadAllBytes(DiscFile(TitleSoundFile)));

    /// <summary>The resident sound image (SYS/SYSSND.BIN): the sound effects and music the game keeps loaded.</summary>
    public SoundImage ResidentSound => _residentSound ??= SoundImage.Decode(System.IO.File.ReadAllBytes(DiscFile(ResidentSoundFile)));

    public const string TitleSoundFile = "SYS/TIT.BIN", ResidentSoundFile = "SYS/SYSSND.BIN";

    private BattleSoundArchive? _battleSound;

    /// <summary>The battles' sound images (BTL/BATLSND.BIN).</summary>
    public BattleSoundArchive BattleSound => _battleSound ??= BattleSoundArchive.Read(Executable, System.IO.File.ReadAllBytes(DiscFile(BattleSoundArchive.File)));

    /// <summary>Record <paramref name="index"/> of the installed CH0.BIN (a playable character's field sprites), decoded on first use.</summary>
    public CharacterRecord Character(int index)
    {
        _characters ??= new CharacterRecord?[CharacterRecord.Count];
        return _characters[index] ??= CharacterRecord.Decode(System.IO.File.ReadAllBytes(DiscFile(CharacterRecord.File)), index);
    }

    /// <summary>
    /// The installed STGMAP.BIN with the field table of the installed WILDARM2.EXE, opened on first use: its numbered
    /// entries are the field rooms and the field's sound images.
    /// </summary>
    public StageMap StageMap => _stageMap ??= new StageMap(DiscFile(StageMap.File), Executable);

    /// <summary>The installed OUTMAP.BIN, the world map's terrain (<see cref="WorldMap"/>), opened on first use.</summary>
    public WorldMap WorldMap => _worldMap ??= new WorldMap(DiscFile(WorldMap.File));

    /// <summary>Field room <paramref name="field"/> (the field number event opcode 0x0D enters), decoded on first use.</summary>
    public FieldRoom Room(int field)
    {
        if (_rooms.TryGetValue(field, out var room)) return room;
        return _rooms[field] = StageMap.Room(field);
    }

    private FormationTable? _formations;

    /// <summary>The enemy formations of the installed WILDARM2.EXE, read on first use.</summary>
    public FormationTable Formations => _formations ??= FormationTable.Read(Executable);

    private EnemyNames? _enemyNames;

    /// <summary>The enemies' names, read from the installed MENU.OVR on first use.</summary>
    public EnemyNames EnemyNames => _enemyNames ??= EnemyNames.Decode(System.IO.File.ReadAllBytes(DiscFile(EnemyNames.File)));

    /// <summary>The name of battle unit <paramref name="unit"/>, or "unit n" when it has none in the list.</summary>
    public string EnemyName(int unit) => EnemyNames[unit] ?? $"unit {unit}";

    private DefaultNames? _defaultNames;
    private ItemNames? _itemNames;
    private ItemStats? _itemStats;
    private CharacterGrowth? _growth;
    private Wol.Games.Wild2.Battle.BattleActions? _battleActions;
    private NewGameData? _newGame;
    private BattleArchive? _battle;

    /// <summary>The battle data (BTL/BATL.BIN through the executable's index), read on first use.</summary>
    public BattleArchive Battle => _battle ??= BattleArchive.Open(Executable, System.IO.File.ReadAllBytes(DiscFile(BattleArchive.File)));

    private readonly Wol.Games.Wild2.Battle.BattleEffectData?[] _effects = new Wol.Games.Wild2.Battle.BattleEffectData?[256];

    /// <summary>Effect group <paramref name="group"/>'s data (<see cref="Wol.Games.Wild2.Battle.BattleEffectData"/>), read from the installed disc on first use.</summary>
    public Wol.Games.Wild2.Battle.BattleEffectData EffectData(int group)
    {
        if (_effects[group] is { } read) return read;
        using var file = System.IO.File.OpenRead(DiscFile(Wol.Games.Wild2.Battle.BattleEffectData.File));
        return _effects[group] = Wol.Games.Wild2.Battle.BattleEffectData.Read(file, group);
    }

    /// <summary>The ARMs (<see cref="BattleArms"/>), read on first use.</summary>
    public BattleArms Arms => _arms ??= BattleArms.Read(Executable);
    private BattleArms? _arms;
    /// <summary>The ARM upgrade costs (<see cref="ArmShop.ReadCosts"/>), read from the installed UTIL.OVR on first use.</summary>
    public ushort[] ArmUpgradeCosts => _armUpgradeCosts ??= ArmShop.ReadCosts(System.IO.File.ReadAllBytes(DiscFile(ArmShop.File)));
    private ushort[]? _armUpgradeCosts;
    /// <summary>The field menu's and shops' words (<see cref="FieldMenuText"/>), read from the installed WILDARM2.EXE on first use.</summary>
    public FieldMenuText MenuWords => _menuWords ??= FieldMenuText.Read(Executable);
    private FieldMenuText? _menuWords;
    /// <summary>The Controller's default buttons (<see cref="ControllerAssignment"/>), read on first use.</summary>
    public ControllerAssignment ControllerDefaults => _controllerDefaults ??= ControllerAssignment.Read(Executable);
    private ControllerAssignment? _controllerDefaults;
    /// <summary>The personal skills (<see cref="PersonalSkills"/>), read from the installed WILDARM2.EXE on first use.</summary>
    public PersonalSkills PersonalSkills => _personalSkills ??= PersonalSkills.Read(Executable);
    private PersonalSkills? _personalSkills;

    /// <summary>The defeat screen's pictures (BATL entry 2), decoded on first use.</summary>
    public BattleDefeatArt BattleDefeat => _battleDefeat ??= BattleDefeatArt.Decode(Battle);
    private BattleDefeatArt? _battleDefeat;
    private SystemPictures? _systemPictures;

    /// <summary>The retail default names, read from the installed UTIL.OVR on first use.</summary>
    public DefaultNames DefaultNames => _defaultNames ??= DefaultNames.Decode(System.IO.File.ReadAllBytes(DiscFile(DefaultNames.File)));

    /// <summary>The items' names, read from the installed WILDARM2.EXE on first use.</summary>
    public ItemNames ItemNames => _itemNames ??= ItemNames.Decode(Executable);

    /// <summary>The items' stat effects, read from the installed WILDARM2.EXE on first use.</summary>
    public ItemStats ItemStats => _itemStats ??= ItemStats.Read(Executable);
    /// <summary>The characters' level tables, read from the installed WILDARM2.EXE on first use.</summary>
    public CharacterGrowth Growth => _growth ??= CharacterGrowth.Read(Executable);
    /// <summary>The battle actions, read from the installed WILDARM2.EXE on first use.</summary>
    public Wol.Games.Wild2.Battle.BattleActions BattleActions => _battleActions ??= Wol.Games.Wild2.Battle.BattleActions.Read(Executable);
    private Wol.Games.Wild2.Battle.BattleSpells? _spells;
    /// <summary>The spells' names and skills (<see cref="Wol.Games.Wild2.Battle.BattleSpells"/>).</summary>
    public Wol.Games.Wild2.Battle.BattleSpells Spells => _spells ??= Wol.Games.Wild2.Battle.BattleSpells.Read(Executable);
    /// <summary>What a new game starts with, decoded from the installed PC0.BIN on first use.</summary>
    public NewGameData NewGame => _newGame ??= NewGameData.Decode(System.IO.File.ReadAllBytes(DiscFile(NewGameData.File)));

    /// <summary>The system pictures (font, icons, faces), decoded from the installed SY0.BIN on first use.</summary>
    public SystemPictures SystemPictures => _systemPictures ??= SystemPictures.Decode(System.IO.File.ReadAllBytes(DiscFile(SystemPictures.File)));

    /// <summary>
    /// The communicator's event program (System's Call, the field menu's Call command: 0x80086E78 asks for UTIL.OVR's mode
    /// 10, whose module, file +0x5A000, is 0x6800 bytes of code at 0x80179800 and 0xA000 bytes of data after them (the
    /// mode table's two sizes, 0x800EB33C), and whose code starts the event machine at the data's +8, 0x80078D38): the data
    /// block, which the game loads at <see cref="CommunicatorOrigin"/> and runs as slot −10 (0x80031084).
    /// </summary>
    public const string UtilFile = "SYS/UTIL.OVR";
    public const int CommunicatorFileOffset = 0x5A000 + 0x6800, CommunicatorLength = 0xA000, CommunicatorSlot = -10, CommunicatorEntry = 8;
    public const uint CommunicatorOrigin = 0x80180000;
    private Wol.Games.Wild2.Events.EventSlot? _communicator;
    public Wol.Games.Wild2.Events.EventSlot Communicator => _communicator ??= Wol.Games.Wild2.Events.EventSlot.Block(CommunicatorSlot,
        System.IO.File.ReadAllBytes(DiscFile(UtilFile)).AsMemory(CommunicatorFileOffset, CommunicatorLength), CommunicatorOrigin, CommunicatorEntry);

    private CharacterSelectArt? _characterSelect;
    private IReadOnlyList<PrologueStart>? _prologues;

    /// <summary>The CHARACTER SELECT pictures, decoded from the installed UTIL.OVR on first use.</summary>
    public CharacterSelectArt CharacterSelect => _characterSelect ??= CharacterSelectArt.Decode(System.IO.File.ReadAllBytes(DiscFile(CharacterSelectArt.File)));

    /// <summary>The three prologue starts, read from the installed WILDARM2.EXE on first use.</summary>
    public IReadOnlyList<PrologueStart> Prologues => _prologues ??= PrologueStart.Decode(System.IO.File.ReadAllBytes(DiscFile(PrologueStart.File)));

    private readonly Dictionary<int, Texture2D> _itemIcons = new();

    /// <summary>
    /// The item's picture (the executable's 0x80083B20: the 12 by 12 cell of SY0's picture 2 that the item number picks
    /// out, in the item's own palette), as a texture; null for an unused item number. The pictures are kept, one per item.
    /// </summary>
    public Texture2D? ItemIcon(int item)
    {
        if (item < 0) return null;
        if (_itemIcons.TryGetValue(item, out var texture)) return texture;
        byte icon = ItemNames.Icon(item);
        if (icon == ItemNames.Unused) return null;
        return _itemIcons[item] = ImageTexture.CreateFromImage(ImageOf(SystemPictures.ItemIcon(item, icon)));
    }

    private readonly Dictionary<int, Texture2D> _toolIcons = new();

    /// <summary>Field tool <paramref name="tool"/>'s 16 by 16 icon from SY0 picture 1 (<see cref="SystemPictures.ToolIcon"/>).</summary>
    public Texture2D? ToolIcon(int tool)
    {
        if (tool < 0 || tool >= SystemPictures.ToolIcons) return null;
        if (_toolIcons.TryGetValue(tool, out var texture)) return texture;
        return _toolIcons[tool] = ImageTexture.CreateFromImage(ImageOf(SystemPictures.ToolIcon(tool)));
    }

    private readonly Dictionary<int, Texture2D> _faces = new();

    /// <summary>
    /// The character's portrait (the system pictures' picture 3, the 32 by 32 cell that holds the character's face), as
    /// a texture; null for a character the sheet does not hold. The pictures are kept, one per character.
    /// </summary>
    public Texture2D? Face(int character)
    {
        if (character < 0 || character >= SystemPictures.Faces) return null;
        if (_faces.TryGetValue(character, out var texture)) return texture;
        return _faces[character] = ImageTexture.CreateFromImage(ImageOf(SystemPictures.Face(character)));
    }

    private readonly Dictionary<int, Texture2D> _commandIcons = new();

    /// <summary>
    /// The command icon of the number <paramref name="index"/> (the system pictures' picture 1, the sixteen by
    /// sixteen icons of the field menu's commands), as a texture. The title bar of a screen of the field menu carries
    /// the icon of the command that opened it (the executable's routine 0x80083690).
    /// </summary>
    public Texture2D? CommandIcon(int index)
    {
        if (index < 0 || index >= FieldMenuText.Commands) return null;
        if (_commandIcons.TryGetValue(index, out var texture)) return texture;
        return _commandIcons[index] = ImageTexture.CreateFromImage(ImageOf(SystemPictures.CommandIcon(index, false)));
    }

    private readonly Dictionary<int, Texture2D> _arrows = new();

    /// <summary>
    /// The equip screen's arrow of the frame <paramref name="frame"/>, pointing up or down (the system pictures'
    /// picture 1), as a texture. The pictures are kept, one per frame and direction.
    /// </summary>
    public Texture2D? Arrow(int frame, bool up)
    {
        int key = frame % SystemPictures.ArrowFrames + (up ? 0 : SystemPictures.ArrowFrames);
        if (_arrows.TryGetValue(key, out var texture)) return texture;
        return _arrows[key] = ImageTexture.CreateFromImage(ImageOf(SystemPictures.Arrow(frame, up)));
    }

    /// <summary>A decoded picture as a Godot image.</summary>
    public static Image ImageOf(Wol.Engine.Imaging.RasterImage picture) =>
        Image.CreateFromData(picture.Width, picture.Height, false, Image.Format.Rgba8, picture.Pixels);

    /// <summary>Installs both discs' verified files (disc 1 first). Throws with a player-facing message on rejection.</summary>
    public void Install(IReadOnlyList<string> discs, Action<string> progress)
    {
        new RetailInstallation(GlobalRoot).Install(discs, progress);
        progress("Installation complete.");
    }
}
