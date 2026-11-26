namespace Shipfaced.Sim
{
    public enum SignOnState : byte { Waiting, LastCall, Countdown, Go }

    public sealed class SignOn
    {
        public const float CountdownSeconds = 5f, LastCallSeconds = 30f;
        float _lastCall, _countdown;
        bool _lastCallRunning, _countdownRunning;
        int _neededAtLastCall;   // Needed(crew) when the running last call started: a joiner raises Needed, not this

        public SignOnState State { get; private set; }

        public float SecondsLeft => State == SignOnState.Countdown ? _countdown
                                  : State == SignOnState.LastCall ? _lastCall : 0f;

        public static int Needed(int crew) => crew <= 0 ? 0 : (crew + 1) / 2;

        public void Tick(float dt, int signed, int crew)
        {
            if (State == SignOnState.Go) return;

            // Last call starts at half the crew. Once running it stops only when signatures fall below both the count it
            // started with and half the crew now, so a joiner never stops it and a leaver can only lower the bar.
            int needed = Needed(crew);
            if (_lastCallRunning && _neededAtLastCall < needed) needed = _neededAtLastCall;
            if (crew <= 0 || signed < needed)
            {
                Reset();
                return;
            }

            if (!_lastCallRunning) { _lastCallRunning = true; _lastCall = LastCallSeconds; _neededAtLastCall = needed; }
            _lastCall -= dt;

            if (signed == crew)
            {
                if (!_countdownRunning) { _countdownRunning = true; _countdown = CountdownSeconds; }
                _countdown -= dt;
            }
            else { _countdownRunning = false; _countdown = 0f; }

            if (_lastCall <= 0f || (_countdownRunning && _countdown <= 0f))
            {
                State = SignOnState.Go;
                _lastCall = _countdown = 0f;
                return;
            }

            State = _countdownRunning ? SignOnState.Countdown : SignOnState.LastCall;
        }

        public void Reset()
        {
            State = SignOnState.Waiting;
            _lastCallRunning = _countdownRunning = false;
            _lastCall = _countdown = 0f;
            _neededAtLastCall = 0;
        }
    }
}
