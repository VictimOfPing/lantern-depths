using System.Collections.Generic;

namespace LanternDepths.Core.Session
{
    public enum MessageTone
    {
        Info,
        Good,
        Bad,
        Loot,
        Important,
    }

    public sealed class LogMessage
    {
        public LogMessage(string text, MessageTone tone, int turn, int count = 1)
        {
            Text = text;
            Tone = tone;
            Turn = turn;
            Count = count;
        }

        public string Text { get; }
        public MessageTone Tone { get; }
        public int Turn { get; internal set; }

        /// <summary>Identical consecutive messages are merged into one line with a counter.</summary>
        public int Count { get; internal set; }
    }

    public sealed class MessageLog
    {
        public const int Capacity = 50;
        private readonly List<LogMessage> _messages = new List<LogMessage>();

        public IReadOnlyList<LogMessage> Messages => _messages;

        internal void Add(string text, MessageTone tone, int turn)
        {
            if (_messages.Count > 0 && _messages[_messages.Count - 1].Text == text)
            {
                LogMessage last = _messages[_messages.Count - 1];
                last.Count++;
                last.Turn = turn;
                return;
            }

            Restore(new LogMessage(text, tone, turn));
        }

        internal void Restore(LogMessage message)
        {
            _messages.Add(message);
            if (_messages.Count > Capacity)
            {
                _messages.RemoveAt(0);
            }
        }
    }
}
