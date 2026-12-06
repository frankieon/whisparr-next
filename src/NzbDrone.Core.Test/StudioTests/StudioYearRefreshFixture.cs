using System;
using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Studios;
using NzbDrone.Core.Movies.Studios.Commands;
using NzbDrone.Core.MovieStats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.StudioTests
{
    // Real studio storage and service; only the metadata source is mocked. The year is the one the metadata service reports.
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

        private void Refresh(Studio studio)
        {
            Mocker.Resolve<RefreshStudioService>().Execute(new RefreshStudiosCommand(new List<int> { studio.Id }));
        }

        [Test]
        public void should_store_the_server_year_on_add()
        {
            GivenStudioInfo(2001);

            Mocker.Resolve<AddStudioService>().AddStudio(NewStudio());

            StoredModel.Year.Should().Be(2001);
        }

        [Test]
        public void should_store_the_server_year_for_studios_added_in_bulk()
        {
            GivenStudioInfo(2001);

            Mocker.Resolve<AddStudioService>().AddStudios(new List<Studio> { NewStudio() });

            StoredModel.Year.Should().Be(2001);
        }

        [Test]
        public void should_leave_the_year_at_zero_when_the_server_has_none()
        {
            Mocker.Resolve<AddStudioService>().AddStudio(NewStudio());

            StoredModel.Year.Should().Be(0);
        }

        [Test]
        public void should_copy_the_server_year_on_refresh()
        {
            var studio = GivenStoredStudio();
            GivenStudioInfo(2001);

            Refresh(studio);

            StoredModel.Year.Should().Be(2001);
        }

        [Test]
        public void should_follow_a_changed_server_year_on_refresh()
        {
            var studio = GivenStoredStudio(year: 1999);
            GivenStudioInfo(2001);

            Refresh(studio);

            StoredModel.Year.Should().Be(2001);
        }

        [Test]
        public void should_keep_the_stored_year_when_the_server_has_none()
        {
            var studio = GivenStoredStudio(year: 1999);

            Refresh(studio);

            StoredModel.Year.Should().Be(1999);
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
    }
}
