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
    public class StudioYearTokenFixture : CoreTest<FileNameBuilder>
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
                    .With(s => s.MovieMetadata.Value.StudioTitle = "The X")
                    .Build();

            _studio = new Studio { ForeignId = StudioForeignId, TpdbNumericId = 4321, Network = "Network", Year = 2016 };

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

        [Test]
        public void studio_year_tokens_render_when_known()
        {
            const string Format = "{Studio Year} {Studio TitleYear} {Studio CleanTitleYear} {Studio TitleTheYear} {Studio CleanTitleTheYear}";
            const string Expected = "2016 The X (2016) The X 2016 X, The (2016) X, The 2016";

            BuildFileName(ItemType.Scene, Format).Should().Be(Expected);
            GetFolder(ItemType.Scene, Format).Should().Be(Expected);
        }

        [Test]
        public void studio_year_tokens_render_when_unknown()
        {
            const string Format = "{[Studio Year]}{Studio TitleYear} {Studio CleanTitleYear} {Studio TitleTheYear} {Studio CleanTitleTheYear}";
            const string Expected = "The X The X X, The X, The";

            _studio.Year = 0;

            BuildFileName(ItemType.Scene, Format).Should().Be(Expected);
            GetFolder(ItemType.Scene, Format).Should().Be(Expected);
        }

        [Test]
        public void studio_year_is_not_doubled()
        {
            _movie.MovieMetadata.Value.StudioTitle = "The X (2015)";

            BuildFileName(ItemType.Scene, "{Studio TitleYear} {Studio CleanTitleYear} {Studio TitleTheYear} {Studio CleanTitleTheYear}")
                .Should().Be("The X (2015) The X 2015 X, The (2015) X, The 2015");
        }

        [TestCase(2016, 2001, "2016")]
        [TestCase(0, 2001, "2001")]
        public void should_prefer_the_stored_year_over_the_metadata_studio(int stored, int embedded, string expected)
        {
            _studio.Year = stored;
            _movie.MovieMetadata.Value.Studio = new StudioResource { Year = embedded };

            BuildFileName(ItemType.Scene, "{Studio Year}").Should().Be(expected);
        }

        [Test]
        public void should_render_nothing_without_a_studio_title()
        {
            _movie.MovieMetadata.Value.StudioTitle = null;

            BuildFileName(ItemType.Scene, "Title {[Studio TitleYear]}{[Studio CleanTitleYear]}{[Studio TitleTheYear]}{[Studio CleanTitleTheYear]}").Should().Be("Title");
        }
    }
}
