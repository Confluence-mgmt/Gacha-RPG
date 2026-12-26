using System;
using System.Collections;
using System.Collections.Generic;

namespace Game.UiKit.Tests
{
    /// <summary>A coroutine whose end is always done, also when something breaks deep inside. Unity just drops a broken one, so what it changed would stay for the next test.</summary>
    public static class Steps
    {
        public static IEnumerator WithEnd(IEnumerator all, Action end)
        {
            var open = new Stack<IEnumerator>();
            open.Push(all);
            while (open.Count > 0)
            {
                bool more;
                try { more = open.Peek().MoveNext(); }
                catch
                {
                    end();
                    throw;
                }
                if (!more) open.Pop();
                else if (open.Peek().Current is IEnumerator inner) open.Push(inner);
                else yield return open.Peek().Current;
            }
            end();
        }
    }
}
