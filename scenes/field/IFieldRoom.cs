// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;
using Wol.Games.Wild2.Field;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The room node's seam (STGMAP rooms: geometry, collision, markers, tile animations, colour tables). The field host
/// owns the event loop and calls these as the scripts command; the room owns what they mean for the room. The room
/// node (FieldRoomView) is added under <see cref="FieldHost.Stage"/> and handed to <see cref="FieldHost.Attach"/>.
/// </summary>
public interface IFieldRoom
{
    /// <summary>The room loaded, or null before the first field entry.</summary>
    FieldRoom? Room { get; }

    /// <summary>
    /// The video memory the room loaded (<see cref="FieldRoom.Vram"/>: its texture pages and colour rows) as the GPU
    /// textures from it, one texel a halfword with the low byte in red and the high byte in green; null before the first
    /// field entry. The task draws (<see cref="FieldHost"/>'s task layers) sample their textures from it.
    /// </summary>
    Godot.Texture2D? Vram { get; }

    /// <summary>Opcode 0x0D: loads <see cref="FieldEntry.Field"/>'s room when it is set; otherwise the room stays.</summary>
    void Enter(in FieldEntry entry);

    /// <summary>Opcode 0x21: a background tile animation runs or stands still.</summary>
    void SetTileAnimation(in TileAnimation animation);

    /// <summary>Opcode 0x20: the room's marker table (resource 203) used as <paramref name="marker"/> says.</summary>
    void UseMarker(in FieldMarker marker);

    /// <summary>A colour-table edit (<see cref="IFieldStage.EditClut"/>), applied before the next frame is drawn.</summary>
    void EditClut(in ClutEdit edit);

    /// <summary>The ground height under a point (<see cref="IFieldStage.GroundHeight"/>), from the room's collision.</summary>
    int GroundHeight(int x, int y, int z, int mode);
}
