using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MetadataSource
{
    [TestFixture]
    public class ScenePageWalkerCompletenessFixture : CoreTest<ScenePageWalker>
    {
        private class FakePacer : ISkyhookPacer
        {
            public DateTime UtcNow { get; private set; } = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            public void Sleep(TimeSpan duration)
            {
                UtcNow += duration;
            }
        }

        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<ISkyhookPacer>(new FakePacer());
        }

        private static ScenePage Page(ScenePageStatus status, string next = null, params string[] pending)
        {
            return new ScenePage
            {
                Status = status,
                NextCursor = next,
                Pending = pending.ToList(),
                RetryAfter = TimeSpan.FromMinutes(1),
                Items = new List<ScenePageItem> { new() { SceneId = "item" } }
            };
        }

        private ScenePageWalkResult Walk(Func<string, int, ScenePage> respond, Func<bool> keepGoing = null)
        {
            var calls = new Dictionary<string, int>();

            return Subject.Walk(
                cursor =>
                {
                    var key = cursor ?? "<null>";
                    calls[key] = calls.GetValueOrDefault(key) + 1;
                    return respond(cursor, calls[key]);
                },
                _ => { },
                keepGoing ?? (() => true));
        }

        [Test]
        public void should_be_complete_when_every_page_was_read()
        {
            var result = Walk((cursor, _) => cursor == null
                ? Page(ScenePageStatus.Complete, "a")
                : Page(ScenePageStatus.Complete));

            result.Complete.Should().BeTrue();
        }

        [Test]
        public void should_be_complete_when_a_pending_page_finishes_on_a_revisit()
        {
            var result = Walk((_, call) => call == 1
                ? Page(ScenePageStatus.Pending, null, "x")
                : Page(ScenePageStatus.Complete));

            result.Complete.Should().BeTrue();
        }

        [Test]
        public void should_be_incomplete_when_stopped()
        {
            var fetched = false;

            var result = Walk(
                (_, _) =>
                {
                    fetched = true;
                    return Page(ScenePageStatus.Complete, "a");
                },
                () => !fetched);

            result.Complete.Should().BeFalse();
        }

        [Test]
        public void studio_year_repeated_cursor_is_incomplete()
        {
            var result = Walk((_, _) => Page(ScenePageStatus.Complete, "a"));

            result.GaveUp.Should().BeEmpty();
            result.Complete.Should().BeFalse();
            ExceptionVerification.ExpectedWarns(1);
        }

        // A stalled page with nothing listed as pending leaves GaveUp empty, so only the flag can tell.
        [Test]
        public void studio_year_stalled_page_is_incomplete()
        {
            var result = Walk((_, _) => Page(ScenePageStatus.Pending));

            result.GaveUp.Should().BeEmpty();
            result.Complete.Should().BeFalse();
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void studio_year_given_up_page_is_incomplete()
        {
            var result = Walk((cursor, _) => cursor == null
                ? Page(ScenePageStatus.Complete, "a")
                : Page(ScenePageStatus.Throttled));

            result.GaveUp.Should().NotBeEmpty();
            result.Complete.Should().BeFalse();
            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
