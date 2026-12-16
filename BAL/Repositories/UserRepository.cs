using DAL.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class UserRepository
    {
        public List<UserBLL> GetAll()
        {
            return new DBHelper().GetTableFromQuery(@"
                SELECT u.ID, u.Name, u.Email, u.RoleID, u.StatusID, r.RoleName
                FROM dbo.[User] u LEFT JOIN dbo.UserRole r ON r.ID = u.RoleID
                WHERE u.StatusID IN (1, 3) ORDER BY u.Name;").Rows.Cast<DataRow>()
                .Select(row => new UserBLL {
                    ID = (int)row["ID"], Name = Convert.ToString(row["Name"]),
                    Email = Convert.ToString(row["Email"]), RoleID = Convert.ToInt32(row["RoleID"]),
                    StatusID = Convert.ToInt32(row["StatusID"]), RoleName = Convert.ToString(row["RoleName"])
                }).ToList();
        }

        public int Save(UserBLL user)
        {
            return Run(@"
                SET XACT_ABORT ON;
                BEGIN TRAN;
                IF NOT EXISTS (SELECT 1 FROM dbo.UserRole WITH (UPDLOCK, HOLDLOCK) WHERE ID=@RoleID AND StatusID=1)
                   OR EXISTS (SELECT 1 FROM dbo.[User] WITH (UPDLOCK, HOLDLOCK) WHERE Email=@Email AND ID<>@ID AND StatusID=1)
                BEGIN
                    ROLLBACK;
                    SELECT 0;
                    RETURN;
                END;
                DECLARE @Affected int;
                IF @ID=0
                BEGIN
                    INSERT dbo.[User] (Name, Email, Password, RoleID, StatusID, CreatedDate, CreatedBy)
                    VALUES (@Name, @Email, @Password, @RoleID, 1, GETDATE(), @By);
                    SET @Affected=@@ROWCOUNT;
                END
                ELSE
                BEGIN
                    UPDATE u SET Name=@Name, Email=@Email, RoleID=@RoleID, Password=COALESCE(@Password,u.Password)
                    FROM dbo.[User] u LEFT JOIN dbo.UserRole r ON r.ID=u.RoleID
                    WHERE u.ID=@ID AND u.StatusID=1 AND (r.RoleName<>N'Administrator' OR u.RoleID=@RoleID);
                    SET @Affected=@@ROWCOUNT;
                END;
                COMMIT;
                SELECT @Affected;",
                new SqlParameter("@ID", user.ID), new SqlParameter("@RoleID", user.RoleID),
                Text("@Name", user.Name, 50), Text("@Email", user.Email, 50),
                Text("@Password", user.Password, 50), Text("@By", user.CreatedBy));
        }

        public int AssignRole(IEnumerable<int> userIds, int roleId)
        {
            var ids = userIds.Distinct().ToArray();
            if (ids.Length == 0 || ids.Any(id => id <= 0) || roleId <= 0)
                return 0;

            var selection = new System.Xml.Linq.XElement("users",
                ids.Select(id => new System.Xml.Linq.XElement("id", id)));
            return Run(@"
                SET XACT_ABORT ON;
                BEGIN TRAN;
                DECLARE @Selected TABLE (ID int PRIMARY KEY);
                INSERT @Selected (ID) SELECT N.Item.value('.', 'int') FROM @Users.nodes('/users/id') N(Item);

                IF NOT EXISTS (SELECT 1 FROM dbo.UserRole WITH (UPDLOCK,HOLDLOCK)
                               WHERE ID=@RoleID AND StatusID=1 AND RoleName<>N'Administrator')
                   OR EXISTS (
                       SELECT 1 FROM @Selected s
                       LEFT JOIN dbo.[User] u WITH (UPDLOCK,HOLDLOCK) ON u.ID=s.ID
                       LEFT JOIN dbo.UserRole r ON r.ID=u.RoleID
                       WHERE u.ID IS NULL OR ISNULL(u.StatusID, 0)<>1 OR r.RoleName=N'Administrator')
                BEGIN
                    COMMIT;
                    SELECT 0;
                    RETURN;
                END;

                UPDATE u SET RoleID=@RoleID
                FROM dbo.[User] u INNER JOIN @Selected s ON s.ID=u.ID;
                DECLARE @Affected int=@@ROWCOUNT;
                COMMIT;
                SELECT @Affected;",
                new SqlParameter("@RoleID", roleId),
                new SqlParameter("@Users", SqlDbType.Xml) { Value = selection.ToString(System.Xml.Linq.SaveOptions.DisableFormatting) });
        }


        public int Delete(int id)
        {
            return Run(@"
                UPDATE u SET StatusID=3
                FROM dbo.[User] u INNER JOIN dbo.UserRole r ON r.ID=u.RoleID
                WHERE u.ID=@ID AND u.StatusID=1 AND r.RoleName<>N'Administrator';
                SELECT @@ROWCOUNT;", new SqlParameter("@ID", id));
        }

        public UserRoleBLL GetActiveAccess(int userId)
        {
            var rows = new DBHelper().GetTableFromQuery(@"
                SELECT r.ID, r.RoleName, r.FormControllers
                FROM dbo.[User] u INNER JOIN dbo.UserRole r ON r.ID=u.RoleID
                WHERE u.ID=@ID AND u.StatusID=1 AND r.StatusID=1;",
                new SqlParameter("@ID", userId));
            if (rows.Rows.Count == 0)
                return null;

            var row = rows.Rows[0];
            return new UserRoleBLL {
                ID = (int)row["ID"], RoleName = (string)row["RoleName"],
                FormControllers = row.Field<string>("FormControllers")
            };
        }

        internal static int Run(string sql, params SqlParameter[] parameters)
        {
            return Convert.ToInt32(DBHelper.ExecuteScalar(sql, CommandType.Text, parameters));
        }

        internal static SqlParameter Text(string name, string value, int size = -1)
        {
            return new SqlParameter(name, SqlDbType.NVarChar, size) { Value = (object)value ?? DBNull.Value };
        }
    }
}
