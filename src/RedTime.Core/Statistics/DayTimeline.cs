using RedTime.Core.Apps;

namespace RedTime.Core.Statistics;

/// <summary>Une app au premier plan, à un moment précis.</summary>
/// <param name="IsAdded">Ajouté à la main, avec une heure de début.</param>
public readonly record struct FrontTime(TrackedApp App, Interval Time, bool IsAdded = false);

/// <summary>Un bloc de la frise.</summary>
/// <param name="App">L'app la plus utilisée du bloc.</param>
/// <param name="Span">Du premier au dernier moment, coupé au jour affiché.</param>
/// <param name="Time">Temps de cette app.</param>
/// <param name="Others">Temps des autres apps dans le même bloc.</param>
public sealed record TimelineBlock(TrackedApp App, Interval Span, TimeSpan Time, TimeSpan Others, bool IsAdded);

/// <summary>
/// Quelle app était devant à chaque moment d'une journée. Un jour passé à changer de fenêtre donnerait des
/// centaines de traits plus fins qu'un point : chaque tranche de cinq minutes revient donc à son app la plus
/// utilisée, et un bloc dit combien de temps les autres y ont pris.
/// </summary>
public static class DayTimeline
{
    /// <summary>Une pause plus courte ne se voit pas non plus.</summary>
    public static readonly TimeSpan Slot = TimeSpan.FromMinutes(5);

    public static IReadOnlyList<TimelineBlock> From(IEnumerable<FrontTime> times, Interval day)
    {
        var slots = new Slice?[(int)Math.Ceiling(day.Duration / Slot)];
        foreach (var time in times.OrderBy(t => t.Time.Start))
        {
            var span = time.Time.Clip(day);
            for (var start = span.Start; start < span.End;)
            {
                var index = (int)((start - day.Start) / Slot);
                var next = day.Start + (Slot * (index + 1));
                var end = span.End < next ? span.End : next;
                (slots[index] ??= new Slice()).Add(time, new Interval(start, end));
                start = end;
            }
        }

        var blocks = new List<TimelineBlock>();
        foreach (var slot in slots)
        {
            if (slot?.ToBlock() is not { } block)
            {
                continue;
            }

            if (blocks.Count > 0 && blocks[^1] is var last
                && last.App.Id == block.App.Id && last.IsAdded == block.IsAdded && block.Span.Start - last.Span.End < Slot)
            {
                blocks[^1] = last with
                {
                    Span = last.Span with { End = block.Span.End },
                    Time = last.Time + block.Time,
                    Others = last.Others + block.Others,
                };
            }
            else
            {
                blocks.Add(block);
            }
        }

        return blocks;
    }

    /// <summary>Ce qui s'est passé dans une tranche.</summary>
    private sealed class Slice
    {
        private readonly List<(TrackedApp App, TimeSpan Time)> _apps = [];
        private Interval _span;
        private bool _isAdded = true;

        public void Add(FrontTime time, Interval part)
        {
            // Ce que RedTime a vu passe avant ce qui a été ajouté à la main.
            if (time.IsAdded && !_isAdded)
            {
                return;
            }

            if (_isAdded && !time.IsAdded)
            {
                _apps.Clear();
                _isAdded = false;
            }

            var known = _apps.FindIndex(a => a.App.Id == time.App.Id);
            _span = _apps.Count == 0 ? part : new(_span.Start, part.End > _span.End ? part.End : _span.End);
            if (known < 0)
            {
                _apps.Add((time.App, part.Duration));
            }
            else
            {
                _apps[known] = (time.App, _apps[known].Time + part.Duration);
            }
        }

        public TimelineBlock ToBlock()
        {
            var (app, time) = _apps.MaxBy(a => a.Time);
            return new TimelineBlock(app, _span, time, _apps.Aggregate(-time, (total, a) => total + a.Time), _isAdded);
        }
    }
}
