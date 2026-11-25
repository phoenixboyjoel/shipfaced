namespace Shipfaced.Sim
{
    public enum SignOnState : byte { Waiting, LastCall, Countdown, Go }

    public sealed class SignOn
    {
        public const float CountdownSeconds = 5f, LastCallSeconds = 30f;
        float _lastCall, _countdown;
        bool _lastCallRunning, _countdownRunning;

        public SignOnState State { get; private set; }

        public float SecondsLeft => State == SignOnState.Countdown ? _countdown
                                  : State == SignOnState.LastCall ? _lastCall : 0f;

        public static int Needed(int crew) => crew <= 0 ? 0 : (crew + 1) / 2;

        public void Tick(float dt, int signed, int crew)
        {
            if (State == SignOnState.Go) return;

            if (crew <= 0 || signed < Needed(crew))
            {
                State = SignOnState.Waiting;
                _lastCallRunning = _countdownRunning = false;
                _lastCall = _countdown = 0f;
                return;
            }

            if (!_lastCallRunning) { _lastCallRunning = true; _lastCall = LastCallSeconds; }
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
        }
    }
}
