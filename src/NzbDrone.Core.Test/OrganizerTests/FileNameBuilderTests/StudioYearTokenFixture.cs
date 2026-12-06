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
            _namingConfig.RenameJav = true;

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
            _namingConfig.StandardJavFormat = format;

            return Subject.BuildFileName(_movie, _movieFile);
        }

        private string GetFolder(ItemType itemType, string format)
        {
            _movie.MovieMetadata.Value.ItemType = itemType;
            _namingConfig.MovieFolderFormat = format;
            _namingConfig.SceneFolderFormat = format;
            _namingConfig.JavFolderFormat = format;

            return Subject.GetMovieFolder(_movie, _namingConfig);
        }

        private void VerifyLookups(int count)
        {
            Mocker.GetMock<IStudioService>().Verify(s => s.FindByForeignId(It.IsAny<string>()), Times.Exactly(count));
        }

        [TestCase(ItemType.Scene, "{Studio Year}", "2016")]
        [TestCase(ItemType.Scene, "{Studio TitleYear}", "The X (2016)")]
        [TestCase(ItemType.Scene, "{Studio CleanTitleYear}", "The X 2016")]
        [TestCase(ItemType.Scene, "{Studio TitleTheYear}", "X, The (2016)")]
        [TestCase(ItemType.Scene, "{Studio CleanTitleTheYear}", "X, The 2016")]
        [TestCase(ItemType.Jav, "{Studio Year}", "2016")]
        [TestCase(ItemType.Jav, "{Studio TitleYear}", "The X (2016)")]
        [TestCase(ItemType.Jav, "{Studio CleanTitleYear}", "The X 2016")]
        [TestCase(ItemType.Jav, "{Studio TitleTheYear}", "X, The (2016)")]
        [TestCase(ItemType.Jav, "{Studio CleanTitleTheYear}", "X, The 2016")]
        [TestCase(ItemType.Scene, "{studio.titletheyear}", "x,.the.(2016)")]
        public void studio_year_tokens_render_when_known(ItemType itemType, string format, string expected)
        {
            BuildFileName(itemType, format).Should().Be(expected);
            GetFolder(itemType, format).Should().Be(expected);
        }

        [TestCase(ItemType.Scene, "Title {[Studio Year]}", "Title")]
        [TestCase(ItemType.Scene, "{Studio TitleYear}", "The X")]
        [TestCase(ItemType.Scene, "{Studio CleanTitleYear}", "The X")]
        [TestCase(ItemType.Scene, "{Studio TitleTheYear}", "X, The")]
        [TestCase(ItemType.Scene, "{Studio CleanTitleTheYear}", "X, The")]
        [TestCase(ItemType.Movie, "Title {(Studio Year)}", "Title")]
        [TestCase(ItemType.Movie, "{Studio TitleYear}", "The X")]
        public void studio_year_tokens_render_when_unknown(ItemType itemType, string format, string expected)
        {
            _studio.Year = 0;

            BuildFileName(itemType, format).Should().Be(expected);
            GetFolder(itemType, format).Should().Be(expected);
        }

        [TestCase("{Studio TitleYear}", "The X (2015)")]
        [TestCase("{Studio CleanTitleYear}", "The X 2015")]
        [TestCase("{Studio TitleTheYear}", "X, The (2015)")]
        [TestCase("{Studio CleanTitleTheYear}", "X, The 2015")]
        public void studio_year_is_not_doubled(string format, string expected)
        {
            _movie.MovieMetadata.Value.StudioTitle = "The X (2015)";

            BuildFileName(ItemType.Scene, format).Should().Be(expected);
        }

        [TestCase("{Studio Year}", "2016")]
        [TestCase("{Studio TitleYear}", "The X (2016)")]
        [TestCase("{Studio CleanTitleYear}", "The X 2016")]
        [TestCase("{Studio TitleTheYear}", "X, The (2016)")]
        [TestCase("{Studio CleanTitleTheYear}", "X, The 2016")]
        public void studio_year_renders_in_movie_names(string format, string expected)
        {
            BuildFileName(ItemType.Movie, format).Should().Be(expected);
            GetFolder(ItemType.Movie, format).Should().Be(expected);
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Jav)]
        [TestCase(ItemType.Movie)]
        public void studio_year_adds_no_lookup(ItemType itemType)
        {
            const string Format = "{Studio Network} {TpdbSiteId} {Studio Year} {Studio TitleYear} {Studio CleanTitleTheYear}";

            BuildFileName(itemType, Format);

            VerifyLookups(1);

            GetFolder(itemType, Format);

            VerifyLookups(2);
        }

        [TestCase(ItemType.Scene)]
        [TestCase(ItemType.Movie)]
        public void should_make_no_lookup_without_a_token_that_needs_it(ItemType itemType)
        {
            BuildFileName(itemType, "{Studio Title}");
            GetFolder(itemType, "{Studio CleanTitle}");

            VerifyLookups(0);
        }

        [Test]
        public void studio_year_movie_file_without_studio_token_makes_no_lookup()
        {
            BuildFileName(ItemType.Movie, "{Movie Title} ({Release Year}) [{Quality Full}]");

            VerifyLookups(0);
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

            BuildFileName(ItemType.Scene, "Title {[Studio TitleYear]}").Should().Be("Title");
        }
    }
}
