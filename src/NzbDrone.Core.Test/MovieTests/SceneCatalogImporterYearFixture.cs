using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.ImportLists.ImportExclusions;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies;
using NzbDrone.Core.Movies.Performers;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MovieTests
{
    [TestFixture]
    public class SceneCatalogImporterYearFixture : CoreTest<SceneCatalogImporter>
    {
        [SetUp]
        public void Setup()
        {
            // "owned" is already in the library and "excluded" is on the exclusion list: neither is added.
            Mocker.GetMock<IMovieService>()
                  .Setup(s => s.FindSceneForeignIds(It.IsAny<List<string>>()))
                  .Returns<List<string>>(ids => ids.Where(i => i == "owned").ToList());
            Mocker.GetMock<IPerformerService>()
                  .Setup(s => s.FindByForeignIds(It.IsAny<List<string>>()))
                  .Returns(new List<Performer>());
            Mocker.GetMock<IImportListExclusionService>()
                  .Setup(s => s.GetAllExclusions())
                  .Returns(new List<ImportListExclusion> { new() { ForeignId = "excluded" } });
            Mocker.GetMock<IAddMovieService>()
                  .Setup(s => s.AddMovies(It.IsAny<List<Movie>>(), true, true))
                  .Returns<List<Movie>, bool, bool>((movies, _, _) => movies);
        }

        private static ScenePageItem Item(string id, int? year)
        {
            return new ScenePageItem { SceneId = id, ReleaseDate = year.HasValue ? new DateTime(year.Value, 6, 1) : null };
        }

        private static ScenePage Page(params ScenePageItem[] items)
        {
            return new ScenePage { Status = ScenePageStatus.Complete, Total = items.Length, Items = items.ToList() };
        }

        private void GivenWalk(ScenePageWalkResult result, params ScenePage[] pages)
        {
            Mocker.GetMock<IScenePageWalker>()
                  .Setup(w => w.Walk(It.IsAny<Func<string, ScenePage>>(), It.IsAny<Action<ScenePage>>(), It.IsAny<Func<bool>>()))
                  .Returns<Func<string, ScenePage>, Action<ScenePage>, Func<bool>>((_, handle, _) =>
                  {
                      foreach (var page in pages)
                      {
                          handle(page);
                      }

                      return result;
                  });
        }

        private SceneCatalogImportResult Import(Func<bool> keepGoing = null)
        {
            return Subject.ImportScenes("Studio", _ => null, id => new Movie { ForeignId = id }, keepGoing ?? (() => true));
        }

        // Page order doesn't matter, and items that are never added still count.
        [Test]
        public void studio_year_walk_reports_earliest_of_all_items()
        {
            GivenWalk(
                new ScenePageWalkResult { Pages = 3, Complete = true },
                Page(Item("new", 2019), Item("undated", null)),
                Page(Item("owned", 2012), Item("new2", 2020)),
                Page(Item("excluded", 2010)));

            var result = Import();

            result.Complete.Should().BeTrue();
            result.EarliestReleaseDate.Should().Be(new DateTime(2010, 6, 1));
        }

        [Test]
        public void studio_year_walk_reports_stopped_as_incomplete()
        {
            GivenWalk(new ScenePageWalkResult { Pages = 1, Stopped = true }, Page(Item("a", 2018)));

            var result = Import(() => false);

            result.Complete.Should().BeFalse();
            result.EarliestReleaseDate.Should().Be(new DateTime(2018, 6, 1));
        }
    }
}
