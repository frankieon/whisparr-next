using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(320)]
    public class add_studio_year : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            // The year of the studio's earliest release. 0 until the metadata source has given it.
            Alter.Table("Studios").AddColumn("Year").AsInt32().NotNullable().WithDefaultValue(0);
        }
    }
}
