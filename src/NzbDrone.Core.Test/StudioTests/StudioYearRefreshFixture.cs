using System;
using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Http;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Jav;
using NzbDrone.Core.Movies.Studios;
using NzbDrone.Core.Movies.Studios.Commands;
using NzbDrone.Core.Movies.Studios.Events;
using NzbDrone.Core.MovieStats;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.StudioTests
{
    // Real studio storage, service and year lookup; only the metadata source and the catalog walk are mocked.
    [TestFixture]
    public class StudioYearRefreshFixture : DbTest<StudioRepository, Studio>
    {
        private const string StudioId = "studio-uuid";

        private StudioService _studioService;

        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<ICacheManager>(Mocker.Resolve<CacheManager>());
            Mocker.SetConstant<IStudioRepository>(Subject);
            _studioService = Mocker.Resolve<StudioService>();
            Mocker.SetConstant<IStudioService>(_studioService);
            Mocker.SetConstant<IStudioYearLookup>(Mocker.Resolve<StudioYearLookup>());

            Mocker.GetMock<IMovieService>()
                  .Setup(s => s.GetByStudioForeignId(It.IsAny<string>()))
                  .Returns(new List<Movie>());
            Mocker.GetMock<IMovieStatisticsService>()
                  .Setup(s => s.MovieStatistics(It.IsAny<List<int>>()))
                  .Returns(new List<MovieStatistics>());
            Mocker.GetMock<IMovieRepository>()
                  .Setup(s => s.GetByStudioForeignId(It.IsAny<string>()))
                  .Returns(new List<Movie>());

            GivenStudioInfo(0);
            GivenScenePage(Page(ScenePageStatus.Complete, 2016));
        }

        private static ScenePage Page(ScenePageStatus status, int year)
        {
            return new ScenePage
            {
                Status = status,
                Total = 1,
                Items = new List<ScenePageItem> { new() { SceneId = $"scene-{year}", ReleaseDate = new DateTime(year, 6, 1) } }
            };
        }

        private void GivenStudioInfo(int serverYear)
        {
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetStudioInfo(StudioId))
                  .Returns(() => new Studio { ForeignId = StudioId, Title = "The Studio", CleanTitle = "thestudio", SortTitle = "studio", Year = serverYear });
        }

        private static Studio NewStudio()
        {
            return new Studio { ForeignId = StudioId, RootFolderPath = "/scenes", QualityProfileId = 1 };
        }

        private void GivenScenePage(ScenePage page)
        {
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioScenePage(StudioId, null)).Returns(page);
        }

        private Studio GivenStoredStudio(bool monitored = false, int year = 0)
        {
            var studio = new Studio
            {
                ForeignId = StudioId,
                Title = "The Studio",
                CleanTitle = "thestudio",
                SortTitle = "studio",
                RootFolderPath = "/scenes",
                QualityProfileId = 1,
                Monitored = monitored,
                Year = year,
                LastInfoSync = DateTime.UtcNow
            };

            return Storage.Insert(studio);
        }

        private void GivenSceneWalk(SceneCatalogImportResult result)
        {
            Mocker.GetMock<ISceneCatalogImporter>()
                  .Setup(s => s.ImportScenes(It.IsAny<string>(), It.IsAny<Func<string, ScenePage>>(), It.IsAny<Func<string, Movie>>(), It.IsAny<Func<bool>>()))
                  .Returns(result);
        }

        private void Refresh(Studio studio)
        {
            Mocker.Resolve<RefreshStudioService>().Execute(new RefreshStudiosCommand(new List<int> { studio.Id }));
        }

        private void ScheduledRefresh(params string[] changed)
        {
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetChangedStudios(It.IsAny<DateTime>()))
                  .Returns(new HashSet<string>(changed));

            Mocker.Resolve<RefreshStudioService>().Execute(new RefreshStudiosCommand { LastStartTime = DateTime.UtcNow.AddDays(-1), Trigger = CommandTrigger.Scheduled });
        }

        private void VerifyScenePageRequests(Times times)
        {
            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioScenePage(It.IsAny<string>(), It.IsAny<string>()), times);
        }

        [Test]
        public void studio_year_stored_on_add()
        {
            Mocker.Resolve<AddStudioService>().AddStudio(NewStudio());

            StoredModel.Year.Should().Be(2016);
        }

        [Test]
        public void should_store_the_year_for_studios_added_in_bulk()
        {
            Mocker.Resolve<AddStudioService>().AddStudios(new List<Studio> { NewStudio() });

            StoredModel.Year.Should().Be(2016);
        }

        [Test]
        public void should_store_the_server_year_on_add()
        {
            GivenStudioInfo(2001);

            Mocker.Resolve<AddStudioService>().AddStudio(NewStudio());

            StoredModel.Year.Should().Be(2001);
            VerifyScenePageRequests(Times.Never());
        }

        [Test]
        public void studio_year_add_succeeds_when_lookup_fails()
        {
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetStudioScenePage(StudioId, null))
                  .Throws(new HttpException(new HttpResponse(new HttpRequest("http://localhost/x"), new HttpHeader(), "")));

            Mocker.Resolve<AddStudioService>().AddStudio(NewStudio());

            StoredModel.Year.Should().Be(0);
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void studio_year_walked_lane_needs_no_extra_request()
        {
            var studio = GivenStoredStudio(monitored: true);
            GivenSceneWalk(new SceneCatalogImportResult(0, 0, true, new DateTime(2012, 3, 1)));

            Refresh(studio);

            StoredModel.Year.Should().Be(2012);
            VerifyScenePageRequests(Times.Never());
        }

        [Test]
        public void should_store_nothing_from_an_incomplete_walk()
        {
            var studio = GivenStoredStudio(monitored: true);
            GivenSceneWalk(new SceneCatalogImportResult(0, 0, false, new DateTime(2012, 3, 1)));

            Refresh(studio);

            StoredModel.Year.Should().Be(0);
            VerifyScenePageRequests(Times.Never());
        }

        [Test]
        public void should_store_the_server_year_seen_on_refresh()
        {
            var studio = GivenStoredStudio(monitored: true);
            GivenStudioInfo(2001);
            GivenSceneWalk(new SceneCatalogImportResult(0, 0, false, null));

            Refresh(studio);

            StoredModel.Year.Should().Be(2001);
        }

        [Test]
        public void studio_year_unwalked_lane_fetches_first_page()
        {
            var studio = GivenStoredStudio();

            Refresh(studio);

            StoredModel.Year.Should().Be(2016);
            VerifyScenePageRequests(Times.Once());
        }

        [Test]
        public void should_combine_a_walked_scene_lane_with_an_unwalked_jav_lane()
        {
            var studio = GivenStoredStudio(monitored: true);
            studio.HasJav = true;
            Storage.Update(studio);

            Mocker.GetMock<IJavAvailability>().Setup(s => s.IsAvailable()).Returns(true);
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioHasJav(StudioId)).Returns(true);
            Mocker.GetMock<IProvideMovieInfo>().Setup(s => s.GetStudioJavPage(StudioId, null)).Returns(Page(ScenePageStatus.Complete, 2007));
            GivenSceneWalk(new SceneCatalogImportResult(0, 0, true, new DateTime(2012, 3, 1)));

            Refresh(studio);

            StoredModel.Year.Should().Be(2007);
            VerifyScenePageRequests(Times.Never());
        }

        [Test]
        public void studio_year_retried_when_change_feed_omits_studio()
        {
            GivenStoredStudio();

            ScheduledRefresh("another-studio");

            StoredModel.Year.Should().Be(2016);
            Mocker.GetMock<IProvideMovieInfo>().Verify(s => s.GetStudioInfo(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_not_look_up_a_studio_that_has_a_year()
        {
            GivenStoredStudio(year: 1999);

            ScheduledRefresh("another-studio");

            StoredModel.Year.Should().Be(1999);
            VerifyScenePageRequests(Times.Never());
        }

        [Test]
        public void studio_year_is_reread_and_never_overwritten()
        {
            var studio = GivenStoredStudio();

            // Something else stores a year while the lookup is waiting on the metadata source.
            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetStudioScenePage(StudioId, null))
                  .Returns(() =>
                  {
                      var other = Storage.Get(studio.Id);
                      other.Year = 1999;
                      other.Website = "https://changed.example";
                      Storage.Update(other);

                      return Page(ScenePageStatus.Complete, 2016);
                  });

            ScheduledRefresh("another-studio");

            StoredModel.Year.Should().Be(1999);
            StoredModel.Website.Should().Be("https://changed.example");

            _studioService.SetYearIfUnset(studio.Id, 2020);

            StoredModel.Year.Should().Be(1999);
        }

        [Test]
        public void should_set_only_the_year()
        {
            var studio = GivenStoredStudio();

            Mocker.GetMock<IProvideMovieInfo>()
                  .Setup(s => s.GetStudioScenePage(StudioId, null))
                  .Returns(() =>
                  {
                      var other = Storage.Get(studio.Id);
                      other.Website = "https://changed.example";
                      Storage.Update(other);

                      return Page(ScenePageStatus.Complete, 2016);
                  });

            ScheduledRefresh("another-studio");

            StoredModel.Year.Should().Be(2016);
            StoredModel.Website.Should().Be("https://changed.example");
        }

        [Test]
        public void studio_year_survives_studio_edit()
        {
            var studio = GivenStoredStudio(year: 2016);

            // Both API versions turn an edit into a model without a year and apply it to the stored studio.
            var edited = _studioService.GetById(studio.Id);
            edited.ApplyChanges(new Studio { QualityProfileId = 2, RootFolderPath = "/other", Tags = new HashSet<int>() });
            _studioService.Update(edited);

            StoredModel.Year.Should().Be(2016);
            StoredModel.QualityProfileId.Should().Be(2);
        }

        // The stats handler runs in the background with the studio as it was when it was updated.
        [Test]
        public void should_keep_the_year_when_the_updated_handler_runs_late()
        {
            var studio = GivenStoredStudio();
            var stale = _studioService.GetById(studio.Id);

            _studioService.SetYearIfUnset(studio.Id, 2016);
            _studioService.HandleAsync(new StudioUpdatedEvent(stale));

            StoredModel.Year.Should().Be(2016);
        }
    }
}
