using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.ParserTests
{
    [TestFixture]
    public class StudioYearParserFixture : CoreTest
    {
        [TestCase("Studio Title (2016) - 2020-01-15 - Scene Name [WEBDL-1080p]", "Studio Title - 2020-01-15 - Scene Name [WEBDL-1080p]")]
        [TestCase("Studio Title (2016) - 2020-01-15 - Scene Name", "Studio Title - 2020-01-15 - Scene Name")]
        [TestCase("StudioTitle (2016) 20 01 15 Performer Name XXX 1080p", "StudioTitle 20 01 15 Performer Name XXX 1080p")]
        [TestCase("StudioTitle.(2016).20.01.15.Performer.Name.XXX.1080p.MP4-GRP", "StudioTitle.20.01.15.Performer.Name.XXX.1080p.MP4-GRP")]
        [TestCase("[Studio Title (2016)] Performer Name - Scene Name (2020-01-15) 1080p", "[Studio Title] Performer Name - Scene Name (2020-01-15) 1080p")]

        // Day first, the other date form that marks the parenthesised year as the studio's.
        [TestCase("[Studio Title (2016)] 15-01-2020 - Scene Name 2160p", "[Studio Title] 15-01-2020 - Scene Name 2160p")]
        public void studio_year_in_name_parses_same_studio_and_date(string withYear, string withoutYear)
        {
            var expected = Parser.Parser.ParseMovieTitle(withoutYear);
            var result = Parser.Parser.ParseMovieTitle(withYear);

            expected.Should().NotBeNull();
            expected.StudioTitle.Should().NotBeNullOrWhiteSpace();
            expected.ReleaseDate.Should().Be("2020-01-15");

            result.Should().NotBeNull();
            result.StudioTitle.Should().Be(expected.StudioTitle);
            result.ReleaseDate.Should().Be(expected.ReleaseDate);

            // What the scene is matched on must not shift either.
            result.ReleaseTokens.Should().Be(expected.ReleaseTokens);
        }

        // Without a full release date the parenthesised year is the title's own.
        [TestCase("Movie Title (2016) 1080p BluRay", "Movie Title", 2016)]
        [TestCase("Movie.Title.(2016).1080p.WEB-DL", "Movie Title", 2016)]
        public void should_keep_the_year_of_a_movie(string name, string title, int year)
        {
            var result = Parser.Parser.ParseMovieTitle(name);

            result.PrimaryMovieTitle.Should().Be(title);
            result.Year.Should().Be(year);
        }
    }
}
