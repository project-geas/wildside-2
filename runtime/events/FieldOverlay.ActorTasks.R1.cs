// SPDX-License-Identifier: AGPL-3.0-only

namespace Wol.Games.Wild2.Events;

/// <summary>
/// Partition-R1 actor task handlers (fingerprints that are 1 mod 5). Each was established by reading the handler's
/// code in the installed slots (the user's allowed last resort) and is written independently over the state its
/// launcher fills.
/// </summary>
public sealed partial class FieldOverlay
{
    /// <summary>
    /// The handler of actor.turn (<see cref="TurnActorModel"/>), 13 slots. While the frames done
    /// (<see cref="TurnDoneWord"/>) are fewer than the frames (<see cref="TurnFramesWord"/>), the step is added (16 bits)
    /// to the model rotation of the actor on the axis (0 x, 1 y, 2 z; another axis turns nothing) and one frame is
    /// counted. When they are not fewer, the task ends and var[0] becomes 0.
    /// </summary>
    [FieldTaskHandler("actor.turn", 0x72ab76beacae24f6ul)]
    internal bool ActorTurnHandler(FieldWorld world, int record)
    {
        if (RecordWords[record, TurnDoneWord] >= RecordWords[record, TurnFramesWord])
        {
            world.Variables[0] = 0;
            return false;
        }
        var body = world.Actor(RecordWords[record, TurnActorWord]);
        short step = RecordWords[record, TurnStepWord];
        switch (RecordWords[record, TurnAxisWord])
        {
            case 0: body.RotationX += step; break;
            case 1: body.RotationY += step; break;
            case 2: body.RotationZ += step; break;
        }
        RecordWords[record, TurnDoneWord]++;
        return true;
    }
}
