using System.IO;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MetadataSource.SkyHook.Resource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Studios;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.OrganizerTests.FileNameBuilderTests
{
    [TestFixture]
    public class StudioNamingTokenFixture : CoreTest<FileNameBuilder>
    {
        private const string StudioForeignId = "6c1d4e2a-9b8f-4c3d-a2e1-7f0b5d9c8e41";

        private Movie _movie;
        private MovieFile _movieFile;
        private NamingConfig _namingConfig;
        private Studio _studio;

        [SetUp]
        public void Setup()
        {
            _movie = Builder<Movie>
                    .CreateNew()
                    .With(s => s.Title = "Title")
                    .With(s => s.MovieMetadata.Value.StudioForeignId = StudioForeignId)
                    .With(s => s.MovieMetadata.Value.StudioTitle = "The Studio's Title")
                    .Build();

            _studio = new Studio { ForeignId = StudioForeignId, TpdbNumericId = 4321, Year = 2016 };

            _namingConfig = NamingConfig.Default;
            _namingConfig.RenameMovies = true;
            _namingConfig.RenameScenes = true;

            _movieFile = new MovieFile { Quality = new QualityModel(Quality.HDTV720p) };

            Mocker.GetMock<INamingConfigService>()
                  .Setup(c => c.GetConfig()).Returns(_namingConfig);

            Mocker.GetMock<IQualityDefinitionService>()
                  .Setup(v => v.Get(It.IsAny<Quality>()))
                  .Returns(new QualityDefinition { Title = "HDTV-720p" });

            Mocker.GetMock<IStudioService>()
                  .Setup(s => s.FindByForeignId(StudioForeignId))
                  .Returns(_studio);
        }

        private string BuildFileName(ItemType itemType, string format)
        {
            _movie.MovieMetadata.Value.ItemType = itemType;
            _namingConfig.StandardMovieFormat = format;
            _namingConfig.StandardSceneFormat = format;

            return Subject.BuildFileName(_movie, _movieFile);
        }

        private string GetFolder(ItemType itemType, string format)
        {
            _movie.MovieMetadata.Value.ItemType = itemType;
            _namingConfig.MovieFolderFormat = format;
            _namingConfig.SceneFolderFormat = format;

            return Subject.GetMovieFolder(_movie, _namingConfig);
        }

        private void VerifyLookups(int count)
        {
            Mocker.GetMock<IStudioService>().Verify(s => s.FindByForeignId(It.IsAny<string>()), Times.Exactly(count));
        }

        [Test]
        public void should_render_TpdbSiteId_in_file_and_folder_name()
        {
            BuildFileName(ItemType.Scene, "Title [{TpdbSiteId}]").Should().Be("Title [4321]");
            GetFolder(ItemType.Scene, "{TpdbSiteId}/Title").Should().Be(Path.Combine("4321", "Title"));
        }

        [Test]
        public void should_render_TpdbSiteId_from_metadata_studio_without_a_lookup()
        {
            _movie.MovieMetadata.Value.Studio = new StudioResource
            {
                Network = "Network",
                ForeignIds = new ExternalIdResource { TpdbNumericId = 99 }
            };

            BuildFileName(ItemType.Movie, "{TpdbSiteId}").Should().Be("99");

            VerifyLookups(0);
        }

        [Test]
        public void should_render_empty_TpdbSiteId_when_the_id_is_unknown()
        {
            _studio.TpdbNumericId = null;

            BuildFileName(ItemType.Scene, "Title {[TpdbSiteId]}").Should().Be("Title");

            _movie.MovieMetadata.Value.StudioForeignId = "unknown";

            BuildFileName(ItemType.Scene, "Title {[TpdbSiteId]}").Should().Be("Title");

            _movie.MovieMetadata.Value.StudioForeignId = null;

            BuildFileName(ItemType.Scene, "Title {[TpdbSiteId]}").Should().Be("Title");

            VerifyLookups(2);
        }

        [Test]
        public void should_share_one_studio_lookup_between_the_stored_studio_tokens()
        {
            _studio.Network = "Network";

            BuildFileName(ItemType.Scene, "{Studio Network} {TpdbSiteId} {Studio Year} {Studio TitleYear}").Should().Be("Network 4321 2016 The Studio's Title (2016)");

            VerifyLookups(1);
        }

        [Test]
        public void should_make_no_lookup_without_a_token_that_needs_it()
        {
            BuildFileName(ItemType.Movie, "{Movie Title} ({Release Year})");
            GetFolder(ItemType.Scene, "{Studio CleanTitle}");

            VerifyLookups(0);
        }

        [Test]
        public void should_render_TpdbMovieId_for_a_movie_in_file_and_folder_name()
        {
            _movie.MovieMetadata.Value.TpdbNumericId = 98765;

            BuildFileName(ItemType.Movie, "Title [{TpdbMovieId}]").Should().Be("Title [98765]");
            GetFolder(ItemType.Movie, "Title [{TpdbMovieId}]").Should().Be("Title [98765]");
        }

        [Test]
        public void should_render_empty_TpdbMovieId_without_numeric_id_or_for_a_scene()
        {
            _movie.MovieMetadata.Value.TpdbNumericId = null;

            BuildFileName(ItemType.Movie, "Title {[TpdbMovieId]}").Should().Be("Title");

            _movie.MovieMetadata.Value.TpdbNumericId = 11782053;

            BuildFileName(ItemType.Scene, "Title {[TpdbMovieId]}").Should().Be("Title");
        }

        [TestCase("The Studio's Title", "Studios Title, The")]
        [TestCase("Studio's Title", "Studios Title")]
        [TestCase("The Studio: Title (US)", "Studio Title, The US")]
        public void should_move_leading_article_in_StudioCleanTitleThe(string title, string expected)
        {
            _movie.MovieMetadata.Value.StudioTitle = title;

            BuildFileName(ItemType.Scene, "{Studio CleanTitleThe}").Should().Be(expected);
            GetFolder(ItemType.Scene, "{Studio CleanTitleThe}").Should().Be(expected);
        }

        [Test]
        public void should_render_empty_StudioCleanTitleThe_without_studio_title()
        {
            _movie.MovieMetadata.Value.StudioTitle = null;

            BuildFileName(ItemType.Scene, "Title {[Studio CleanTitleThe]}").Should().Be("Title");
        }
    }
}
