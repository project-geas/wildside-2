// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using System.Text;

namespace Wol.Games.Wild2.Title;

/// <summary>
/// The start menu's words, read from EXE/WILDARM2.EXE on disc 1, where they are stored as zero-terminated ASCII at
/// fixed places in the verified file: the start menu's three items and the save screen's Save, the two slot names, the
/// slot and status messages, the new game, load and save questions and their two answers, the card's working and
/// result messages, and the saved game summary's LV and Play time.
/// </summary>
public sealed class MenuText
{
    public const string File = "EXE/WILDARM2.EXE";

    public string Load { get; }
    public string Save { get; }
    public string NewGame { get; }
    public string MemoryCardManagement { get; }
    public string Slot1 { get; }
    public string Slot2 { get; }
    public string NoGamesFound { get; }
    public string NotInserted { get; }
    public string ConfirmNewGame { get; }
    public string Checking { get; }
    public string Level { get; }
    public string PlayTime { get; }
    public string ConfirmLoad { get; }
    public string ConfirmSave { get; }
    public string ConfirmOverwrite { get; }
    public string Loading { get; }
    public string LoadFailed { get; }
    public string Saving { get; }
    public string SaveCompleted { get; }
    public string SaveFailed { get; }
    public string Delete { get; }
    public string CancelDelete { get; }
    public string DeleteDescription { get; }
    public string RestoreDescription { get; }
    public string ConfirmDelete { get; }
    public string ConfirmRestore { get; }
    public string Deleting { get; }
    public string DeleteCompleted { get; }
    public string DeleteFailed { get; }
    public string RestoreCompleted { get; }
    public string RestoreFailed { get; }
    public string DoNotRemove { get; }
    public string Yes { get; }
    public string No { get; }

    private MenuText(byte[] exe)
    {
        Load = Read(exe, 0xE0B8);
        Save = Read(exe, 0xE0BD);
        NewGame = Read(exe, 0xE0C2);
        MemoryCardManagement = Read(exe, 0xE0CB);
        Slot1 = Read(exe, 0xE164);
        Slot2 = Read(exe, 0xE16B);
        NoGamesFound = Read(exe, 0xE190);
        NotInserted = Read(exe, 0xE3B7);
        ConfirmNewGame = Read(exe, 0xE1ED);
        Checking = Read(exe, 0xE172);
        Level = Read(exe, 0xE19F);
        PlayTime = Read(exe, 0xE1A2);
        ConfirmLoad = Read(exe, 0xE1CB);
        ConfirmSave = Read(exe, 0xE1DC);
        Loading = Read(exe, 0xE283);
        LoadFailed = Read(exe, 0xE29A);
        Saving = Read(exe, 0xE2A6);
        SaveCompleted = Read(exe, 0xE2AD);
        SaveFailed = Read(exe, 0xE2BC);
        Delete = Read(exe, 0xE0E7);
        CancelDelete = Read(exe, 0xE0EE);
        DeleteDescription = Read(exe, 0xE125);
        RestoreDescription = Read(exe, 0xE145);
        ConfirmDelete = Read(exe, 0xE22C);
        ConfirmRestore = Read(exe, 0xE23E);
        Deleting = Read(exe, 0xE2EB);
        DeleteCompleted = Read(exe, 0xE2F4);
        DeleteFailed = Read(exe, 0xE305);
        RestoreCompleted = Read(exe, 0xE313);
        RestoreFailed = Read(exe, 0xE325);
        DoNotRemove = Read(exe, 0xE401);
        ConfirmOverwrite = Read(exe, 0xE422);
        Yes = Read(exe, 0x8541);
        No = Read(exe, 0x8545);
    }

    /// <summary>Reads the words from the verified WILDARM2.EXE. Throws <see cref="InvalidDataException"/> when one is not text.</summary>
    public static MenuText Decode(byte[] exe) => new(exe);

    private static string Read(byte[] exe, int offset)
    {
        int end = offset;
        while (end < exe.Length && end - offset < 64 && exe[end] != 0)
        {
            if (exe[end] < 0x20 || exe[end] > 0x7E) throw new InvalidDataException($"The menu text at {offset:X} is not text.");
            end++;
        }
        if (end == offset || end >= exe.Length || exe[end] != 0) throw new InvalidDataException($"The menu text at {offset:X} does not end.");
        return Encoding.ASCII.GetString(exe, offset, end - offset);
    }
}
