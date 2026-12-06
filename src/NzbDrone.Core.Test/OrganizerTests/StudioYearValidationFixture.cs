using FluentAssertions;
using FluentValidation;
using NUnit.Framework;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.OrganizerTests
{
    [TestFixture]
    public class StudioYearValidationFixture : CoreTest
    {
        private class FolderFormatValidator : AbstractValidator<NamingConfig>
        {
            public FolderFormatValidator()
            {
                RuleFor(c => c.SceneFolderFormat).ValidSceneFolderFormat();
            }
        }

        private static bool IsValid(string format)
        {
            return new FolderFormatValidator().Validate(new NamingConfig { SceneFolderFormat = format }).IsValid;
        }

        [TestCase("{Studio TitleYear}")]
        [TestCase("{Studio CleanTitleTheYear}")]
        public void studio_year_title_tokens_are_accepted(string format)
        {
            IsValid(format).Should().BeTrue();
        }

        [Test]
        public void studio_year_alone_is_rejected()
        {
            IsValid("{Studio Year}").Should().BeFalse();
        }
    }
}
