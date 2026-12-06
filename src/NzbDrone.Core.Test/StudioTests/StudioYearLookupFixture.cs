using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Jav;
using NzbDrone.Core.Movies.Studios;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.StudioTests
{
    [TestFixture]
    public class StudioYearLookupFixture : CoreTest<StudioYearLookup>
    {
        private const string StudioId = "studio-uuid";

        [SetUp]
        public void Setup()
        {
            GivenScenePage(Page(ScenePageStatus.Complete, Item("s1", "2019-11-10"), Item("s2", "2016-06-13")));
        }

        private static ScenePageItem Item(string id, string releaseDate)
        {
            return new ScenePageItem { SceneId = id, ReleaseDate = releaseDate == null ? null : DateTime.Parse(releaseDate) };
        }

        private static ScenePage Page(ScenePageStatus status, params ScenePageItem[] items)
        {
            return new ScenePage { Status = status, Total = items.Length, Items = items.ToList() };
        }

        private void GivenScenePage(ScenePage page)
        {
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioScenePage(StudioId, null)).Returns(page);
        }

        private void GivenJavPage(ScenePage page)
        {
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioJavPage(StudioId, null)).Returns(page);
        }

        private void GivenJavAvailable()
        {
            Mocker.GetMock<IJavAvailability>().Setup(s => s.IsAvailable()).Returns(true);
        }

        private int Find(int serverYear = 0, bool? hasJav = null, SceneCatalogImportResult sceneWalk = null, SceneCatalogImportResult javWalk = null)
        {
            return Subject.Find(StudioId, serverYear, hasJav, sceneWalk, javWalk);
        }

        private void VerifyNoPageRequests()
        {
            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioScenePage(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioJavPage(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void studio_year_server_value_wins()
        {
            GivenJavAvailable();

            Find(serverYear: 2001).Should().Be(2001);

            VerifyNoPageRequests();
        }

        [Test]
        public void studio_year_first_page_is_earliest_and_evicted()
        {
            Find().Should().Be(2016);

            Mocker.GetMock<IProvideMovieInfo>()
                  .Verify(s => s.ForgetPrefetched(It.Is<IEnumerable<string>>(i => i.SequenceEqual(new[] { "s1", "s2" })), It.Is<IEnumerable<string>>(p => !p.Any())), Times.Once());
        }

        [TestCase(ScenePageStatus.Pending)]
        [TestCase(ScenePageStatus.Building)]
        [TestCase(ScenePageStatus.Throttled)]
        public void studio_year_incomplete_page_or_error_is_zero(ScenePageStatus status)
        {
            GivenScenePage(Page(status, Item("s1", "2016-06-13")));

            Find().Should().Be(0);

            // Whatever the page held was cached by the client, so it is evicted whatever the status.
            Mocker.GetMock<IProvideMovieInfo>()
                  .Verify(s => s.ForgetPrefetched(It.Is<IEnumerable<string>>(i => i.SequenceEqual(new[] { "s1" })), It.IsAny<IEnumerable<string>>()), Times.Once());
        }

        [Test]
        public void should_be_zero_when_the_first_page_fails()
        {
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetStudioScenePage(StudioId, null))
                  .Throws(new HttpException(new HttpResponse(new HttpRequest("http://localhost/x"), new HttpHeader(), "")));

            Find().Should().Be(0);

            ExceptionVerification.ExpectedWarns(1);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void should_be_zero_when_a_walk_was_not_complete_without_asking_again(bool dated)
        {
            var walk = new SceneCatalogImportResult(0, 0, false, dated ? new DateTime(2016, 1, 1) : null);

            Find(sceneWalk: walk).Should().Be(0);

            VerifyNoPageRequests();
        }

        [Test]
        public void should_be_zero_when_nothing_is_dated()
        {
            GivenScenePage(Page(ScenePageStatus.Complete, Item("s1", null)));

            Find().Should().Be(0);
        }

        [TestCase("2019-01-01", "2007-01-26", 2007)]
        [TestCase("2005-01-01", "2007-01-26", 2005)]
        [TestCase(null, "2007-01-26", 2007)]
        public void studio_year_covers_the_jav_lane(string scene, string jav, int expected)
        {
            GivenJavAvailable();
            GivenScenePage(scene == null ? Page(ScenePageStatus.Complete) : Page(ScenePageStatus.Complete, Item("s1", scene)));
            GivenJavPage(Page(ScenePageStatus.Complete, Item("j1", jav)));

            Find(hasJav: true).Should().Be(expected);
        }

        [Test]
        public void should_be_zero_when_only_the_jav_lane_is_incomplete()
        {
            GivenJavAvailable();
            GivenJavPage(Page(ScenePageStatus.Building));

            Find(hasJav: true).Should().Be(0);
        }

        [Test]
        public void should_ignore_jav_when_unavailable()
        {
            Find(hasJav: true).Should().Be(2016);

            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioJavPage(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioHasJav(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void studio_year_unknown_jav_writes_nothing()
        {
            GivenJavAvailable();
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioHasJav(StudioId)).Returns((bool?)null);

            Find().Should().Be(0);

            VerifyNoPageRequests();
        }

        [TestCase(true, 2007)]
        [TestCase(false, 2016)]
        public void should_ask_whether_jav_applies_when_the_caller_does_not_know(bool answer, int expected)
        {
            GivenJavAvailable();
            GivenJavPage(Page(ScenePageStatus.Complete, Item("j1", "2007-01-26")));
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioHasJav(StudioId)).Returns(answer);

            Find().Should().Be(expected);
        }
    }
}
