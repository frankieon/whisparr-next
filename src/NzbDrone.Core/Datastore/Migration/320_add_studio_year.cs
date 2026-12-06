using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(320)]
    public class add_studio_year : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Studios").AddColumn("Year").AsInt32().NotNullable().WithDefaultValue(0);
        }
    }
}
