using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.MetadataSource;
using NzbDrone.Core.Movies.Jav;

namespace NzbDrone.Core.Movies.Studios
{
    public interface IStudioYearLookup
    {
        // The studio's year from the metadata source's catalogue, or 0 when it can't be known for certain. Never throws.
        // serverYear is the year on the studio record, 0 when it has none. hasJav is null when the caller doesn't know.
        // sceneWalk and javWalk are the walks this refresh already made; null for a lane it didn't walk.
        int Find(string foreignId, int serverYear, bool? hasJav, SceneCatalogImportResult sceneWalk, SceneCatalogImportResult javWalk);
    }

    public class StudioYearLookup : IStudioYearLookup
    {
        private readonly IProvideMovieInfo _movieInfo;
        private readonly IJavAvailability _javAvailability;
        private readonly Logger _logger;

        public StudioYearLookup(IProvideMovieInfo movieInfo, IJavAvailability javAvailability, Logger logger)
        {
            _movieInfo = movieInfo;
            _javAvailability = javAvailability;
            _logger = logger;
        }

        public int Find(string foreignId, int serverYear, bool? hasJav, SceneCatalogImportResult sceneWalk, SceneCatalogImportResult javWalk)
        {
            if (serverYear > 0)
            {
                return serverYear;
            }

            try
            {
                var javApplies = false;

                if (_javAvailability.IsAvailable())
                {
                    var answer = hasJav ?? _movieInfo.GetStudioHasJav(foreignId);

                    if (!answer.HasValue)
                    {
                        return 0;
                    }

                    javApplies = answer.Value;
                }

                if (!TryGetEarliest(sceneWalk, () => _movieInfo.GetStudioScenePage(foreignId, null), out var earliest))
                {
                    return 0;
                }

                if (javApplies)
                {
                    if (!TryGetEarliest(javWalk, () => _movieInfo.GetStudioJavPage(foreignId, null), out var earliestJav))
                    {
                        return 0;
                    }

                    earliest = Earliest(new[] { earliest, earliestJav });
                }

                return earliest?.Year ?? 0;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Couldn't find the year of studio {0}, it will be tried again on the next refresh", foreignId);

                return 0;
            }
        }

        public static DateTime? Earliest(IEnumerable<DateTime?> dates)
        {
            // Placeholder dates such as year 1 are not releases.
            return dates.Where(d => d?.Year > 1800).Min();
        }

        // False when the lane gave no complete answer. A complete lane without any dated item gives a null date.
        private bool TryGetEarliest(SceneCatalogImportResult walk, Func<ScenePage> fetchFirstPage, out DateTime? earliest)
        {
            if (walk != null)
            {
                earliest = walk.EarliestReleaseDate;

                return walk.Complete;
            }

            var page = fetchFirstPage();
            var items = page.Items ?? new List<ScenePageItem>();

            try
            {
                // The source lists oldest first, so a complete first page holds the earliest release.
                earliest = Earliest(items.Select(i => i.ReleaseDate));

                return page.Status == ScenePageStatus.Complete;
            }
            finally
            {
                _movieInfo.ForgetPrefetched(items.Select(i => i.SceneId).ToList(), Array.Empty<string>());
            }
        }
    }
}
