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

            _studio = new Studio { ForeignId = StudioForeignId, TpdbNumericId = 4321 };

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

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_TpdbSiteId_in_file_name(ItemType itemType)
        {
            BuildFileName(itemType, "Title [{TpdbSiteId}]").Should().Be("Title [4321]");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_TpdbSiteId_in_folder_name(ItemType itemType)
        {
            GetFolder(itemType, "{TpdbSiteId}/Title").Should().Be(Path.Combine("4321", "Title"));
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_empty_TpdbSiteId_when_studio_has_no_numeric_id(ItemType itemType)
        {
            _studio.TpdbNumericId = null;

            BuildFileName(itemType, "Title {[TpdbSiteId]}").Should().Be("Title");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_empty_TpdbSiteId_when_studio_is_not_stored(ItemType itemType)
        {
            _movie.MovieMetadata.Value.StudioForeignId = "unknown";

            BuildFileName(itemType, "Title {[TpdbSiteId]}").Should().Be("Title");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_empty_TpdbSiteId_without_studio(ItemType itemType)
        {
            _movie.MovieMetadata.Value.StudioForeignId = null;

            BuildFileName(itemType, "Title {[TpdbSiteId]}").Should().Be("Title");

            Mocker.GetMock<IStudioService>().Verify(s => s.FindByForeignId(It.IsAny<string>()), Times.Never());
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_TpdbSiteId_from_metadata_studio_without_a_lookup(ItemType itemType)
        {
            _movie.MovieMetadata.Value.Studio = new StudioResource
            {
                Network = "Network",
                ForeignIds = new ExternalIdResource { TpdbNumericId = 99 }
            };

            BuildFileName(itemType, "{TpdbSiteId}").Should().Be("99");

            Mocker.GetMock<IStudioService>().Verify(s => s.FindByForeignId(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_share_one_studio_lookup_between_network_and_TpdbSiteId()
        {
            _studio.Network = "Network";

            BuildFileName(ItemType.Scene, "{Studio Network} {TpdbSiteId}").Should().Be("Network 4321");

            Mocker.GetMock<IStudioService>().Verify(s => s.FindByForeignId(StudioForeignId), Times.Once());
        }

        [Test]
        public void should_show_TpdbSiteId_in_naming_samples()
        {
            _namingConfig.StandardMovieFormat = "{TpdbSiteId}";
            _namingConfig.StandardSceneFormat = "{TpdbSiteId}";
            var samples = new FileNameSampleService(Subject);

            samples.GetMovieSample(_namingConfig).FileName.Should().Be("1234");
            samples.GetSceneSample(_namingConfig).FileName.Should().Be("1234");
        }

        [Test]
        public void should_show_TpdbMovieId_in_movie_naming_sample()
        {
            _namingConfig.StandardMovieFormat = "{TpdbMovieId}";

            new FileNameSampleService(Subject).GetMovieSample(_namingConfig).FileName.Should().Be("123456");
        }

        [Test]
        public void should_render_TpdbMovieId_for_a_movie()
        {
            _movie.MovieMetadata.Value.TpdbNumericId = 98765;

            BuildFileName(ItemType.Movie, "Title [{TpdbMovieId}]").Should().Be("Title [98765]");
            GetFolder(ItemType.Movie, "Title [{TpdbMovieId}]").Should().Be("Title [98765]");
        }

        [Test]
        public void should_render_empty_TpdbMovieId_without_numeric_id()
        {
            _movie.MovieMetadata.Value.TpdbNumericId = null;

            BuildFileName(ItemType.Movie, "Title {[TpdbMovieId]}").Should().Be("Title");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Jav)]
        public void should_render_empty_TpdbMovieId_for_a_non_movie(ItemType itemType)
        {
            // The stored numeric id of a scene is a scene id, not a movie id.
            _movie.MovieMetadata.Value.TpdbNumericId = 11782053;
            _namingConfig.RenameJav = true;
            _namingConfig.StandardJavFormat = "Title {[TpdbMovieId]}";

            BuildFileName(itemType, "Title {[TpdbMovieId]}").Should().Be("Title");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_StudioCleanTitleThe_in_file_name(ItemType itemType)
        {
            BuildFileName(itemType, "{Studio CleanTitleThe}").Should().Be("Studios Title, The");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_StudioCleanTitleThe_in_folder_name(ItemType itemType)
        {
            GetFolder(itemType, "{Studio CleanTitleThe}").Should().Be("Studios Title, The");
        }

        [TestCase("Studio's Title", "Studios Title")]
        [TestCase("The Studio: Title (US)", "Studio Title, The US")]
        [TestCase("A Studio & Co", "Studio and Co, A")]
        public void should_move_leading_article_in_StudioCleanTitleThe(string title, string expected)
        {
            _movie.MovieMetadata.Value.StudioTitle = title;

            BuildFileName(ItemType.Scene, "{Studio CleanTitleThe}").Should().Be(expected);
        }

        [Test]
        public void should_apply_separator_and_case_to_StudioCleanTitleThe()
        {
            BuildFileName(ItemType.Scene, "{studio.cleantitlethe}").Should().Be("studios.title,.the");
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_render_empty_StudioCleanTitleThe_without_studio_title(ItemType itemType)
        {
            _movie.MovieMetadata.Value.StudioTitle = null;

            BuildFileName(itemType, "Title {[Studio CleanTitleThe]}").Should().Be("Title");
        }
    }
}
