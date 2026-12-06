using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.OrganizerTests
{
    [TestFixture]
    public class StudioYearSampleFixture : CoreTest<FileNameBuilder>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IQualityDefinitionService>()
                  .Setup(v => v.Get(It.IsAny<Quality>()))
                  .Returns(new QualityDefinition { Title = "Bluray-1080p" });
        }

        [TestCase("{Studio Year}", "2009")]
        [TestCase("{Studio TitleYear}", "{0} (2009)")]
        [TestCase("{Studio CleanTitleYear}", "{0} 2009")]
        [TestCase("{Studio TitleTheYear}", "{0} (2009)")]
        [TestCase("{Studio CleanTitleTheYear}", "{0} 2009")]
        public void studio_year_shows_in_every_sample(string format, string expected)
        {
            var config = NamingConfig.Default;
            config.RenameMovies = true;
            config.RenameScenes = true;
            config.RenameJav = true;
            config.StandardMovieFormat = format;
            config.StandardSceneFormat = format;
            config.StandardJavFormat = format;
            config.MovieFolderFormat = format;
            config.SceneFolderFormat = format;
            config.JavFolderFormat = format;

            var samples = new FileNameSampleService(Subject);
            var studio = string.Format(expected, "Studio Title");
            var javStudio = string.Format(expected, "Absolutely Perfect");

            samples.GetMovieSample(config).FileName.Should().Be(studio);
            samples.GetSceneSample(config).FileName.Should().Be(studio);
            samples.GetJavSample(config).FileName.Should().Be(javStudio);
            samples.GetMovieFolderSample(config).Should().Be(studio);
            samples.GetSceneFolderSample(config).Should().Be(studio);
            samples.GetJavFolderSample(config).Should().Be(javStudio);
        }
    }
}
