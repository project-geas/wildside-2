// SPDX-License-Identifier: AGPL-3.0-only
using Wol.Games.Wild2.Events;

namespace Wol.Games.Wild2.Scenes.Field;

/// <summary>
/// The room node's seam (STGMAP rooms: geometry, collision, markers, tile animations, colour tables). The field host
/// owns the event loop and calls these as the scripts command; the room owns what they mean for the room. A room node
/// is added under <see cref="FieldHost.Stage"/> and handed to <see cref="FieldHost.Attach"/>.
/// </summary>
public interface IFieldRoom
{
    /// <summary>Opcode 0x0D: the leader enters <paramref name="entry"/>'s field (loading it when
    /// <see cref="FieldEntry.Field"/> is set), or is placed in this one.</summary>
    void Enter(in FieldEntry entry);

    /// <summary>Opcode 0x1E: the field changes to <paramref name="change"/>'s room.</summary>
    void Change(in RoomChange change);

    /// <summary>Opcode 0x21: a background tile animation runs or stands still.</summary>
    void SetTileAnimation(in TileAnimation animation);

    /// <summary>Opcode 0x20: the room's marker table (resource 203) used as <paramref name="marker"/> says.</summary>
    void UseMarker(in FieldMarker marker);

    /// <summary>A colour-table edit (<see cref="IFieldStage.EditClut"/>), applied before the next frame is drawn.</summary>
    void EditClut(in ClutEdit edit);

    /// <summary>The ground height under a point (<see cref="IFieldStage.GroundHeight"/>), from the room's collision.</summary>
    int GroundHeight(int x, int y, int z, int mode);
}
