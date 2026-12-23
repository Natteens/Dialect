using Dialect.Blackboards;
using Dialect.Core;

namespace Dialect.Executors
{
    public sealed class DialectExecutionContext
    {
        internal DialectExecutionContext(DialectDirector director, DialectSession session)
        {
            Director = director;
            Session = session;
        }

        public DialectDirector Director { get; }
        public DialectSession Session { get; }
        public DialectRuntimeGraph Graph => Session.Graph;
        public DialectVariableStore Variables => Session.Variables;
        public object UserData => Session.UserData;

        public bool TryGetUserData<T>(out T value)
        {
            if (UserData is T typed)
            {
                value = typed;
                return true;
            }

            value = default;
            return false;
        }

        public void ReportResolvedValue(string portId, string value) => TrackValue(portId, value ?? string.Empty);

        internal void TrackValue<T>(string portId, T value)
        {
            if (Session.TrackValue(portId, value, out var preview))
                Director.ReportValue(Session, new DialectValuePreview(portId, preview));
        }
    }
}
