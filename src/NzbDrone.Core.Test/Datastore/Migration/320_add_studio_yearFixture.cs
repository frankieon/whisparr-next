using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration
{
    [TestFixture]
    public class Add_studio_yearFixture : MigrationTest<add_studio_year>
    {
        [Test]
        public void studio_year_existing_rows_are_zero()
        {
            var db = WithMigrationTestDb(c =>
            {
                c.Insert.IntoTable("Studios").Row(new
                {
                    ForeignId = "studio-foreign-id",
                    QualityProfileId = 1,
                    RootFolderPath = "/movies",
                    SearchOnAdd = false,
                    Title = "Existing Studio",
                    CleanTitle = "existingstudio",
                    Images = "[]",
                    Monitored = false,
                    MoviesMonitored = false,
                    Status = 0,
                    TmdbId = 0,
                    MovieCount = 0,
                    SceneCount = 0,
                    TotalMovieCount = 0,
                    TotalSceneCount = 0,
                    SizeOnDisk = 0,
                    Tags = "[]"
                });
            });

            db.Query<StudioYear320>("SELECT \"Year\" FROM \"Studios\"").Single().Year.Should().Be(0);
        }
    }

    public class StudioYear320
    {
        public int Year { get; set; }
    }
}
