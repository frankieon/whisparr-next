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
        [Test]
        public void studio_tokens_show_in_every_sample()
        {
            Mocker.GetMock<IQualityDefinitionService>()
                  .Setup(v => v.Get(It.IsAny<Quality>()))
                  .Returns(new QualityDefinition { Title = "Bluray-1080p" });

            const string Format = "{TpdbSiteId}-{TpdbMovieId}-{Studio Year}-{Studio TitleYear}";

            var config = NamingConfig.Default;
            config.RenameMovies = true;
            config.RenameScenes = true;
            config.RenameJav = true;
            config.StandardMovieFormat = Format;
            config.StandardSceneFormat = Format;
            config.StandardJavFormat = Format;

            var samples = new FileNameSampleService(Subject);

            samples.GetMovieSample(config).FileName.Should().Be("1234-123456-2009-Studio Title (2009)");
            samples.GetSceneSample(config).FileName.Should().Be("1234-2009-Studio Title (2009)");
            samples.GetJavSample(config).FileName.Should().Be("-2009-Absolutely Perfect (2009)");
        }
    }
}
