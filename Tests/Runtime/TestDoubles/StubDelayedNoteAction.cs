// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using Ukai.ReplayableActions;
using VYaml.Annotations;
using DelayType = Ukai.ReplayableActions.DelayType;

namespace Ukai.TestDoubles
{
    // A NoteAction that the Delayer waits before, as it does before an operation action.
    // Its replay does not depend on time, so it starts even at time scale zero.
    [YamlObject]
    public partial class StubDelayedNoteAction : NoteAction
    {
        [YamlIgnore]
        public override DelayType DelayType => DelayType.DelayBeforeAction;

        [YamlConstructor]
        public StubDelayedNoteAction()
        {
        }
    }
}
