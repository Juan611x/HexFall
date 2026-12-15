using System.Collections.Generic;

namespace HexFall.UI
{
    public enum TutorialCardState { Active, Done, Complete }

    // The colour a spell step tints its title with.
    public enum TutorialAccent { None, Fire, Water, Earth }

    // The art in the card's picture well.
    public enum TutorialPicture { None, WasdKeys, SpaceKey, HealthPotion, ShieldRefill, Dummy, Check }

    public enum TutorialObjectiveIcon { None, OrbFire, OrbWater, OrbEarth }

    // One line of a step's objective list; Text is message markup (see TutorialMarkup).
    public sealed class TutorialObjectiveModel
    {
        public string Text = string.Empty;
        public TutorialObjectiveIcon Icon;
        public bool Done;
    }

    // Everything the HUD card shows for one moment of the tutorial. Plain data: the presenter builds it,
    // the view only draws it.
    public sealed class TutorialCardModel
    {
        public TutorialCardState State;

        // "Tutorial", or "Done" on a done card.
        public string Eyebrow = string.Empty;

        // "3 / 10", or "Intro" on an info step.
        public string Counter = string.Empty;

        public string Title = string.Empty;
        public TutorialAccent TitleAccent;

        // Message markup (see TutorialMarkup).
        public string Message = string.Empty;

        // Footnote under the message; empty when there is none.
        public string Note = string.Empty;

        public TutorialPicture Picture;

        // True when the card lists objectives (the card is wider then).
        public bool Wide;

        public IReadOnlyList<TutorialObjectiveModel> Objectives = new TutorialObjectiveModel[0];

        public bool HasAmount;
        public string AmountLabel = string.Empty;

        // "6.0 / 10 m"
        public string AmountText = string.Empty;
        public float AmountFill01;

        // Info steps show how far their delay has run.
        public bool HasTimer;
        public float TimerFill01;

        public int PipCount;
        public int PipsDone;

        // The pip of the step in progress; -1 when none is (the tutorial is complete).
        public int PipCurrent = -1;
    }
}
