using DAL.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using WebAPICode.Helpers;

namespace BAL.Repositories
{
    public class UserRoleRepository
    {
        public List<UserRoleBLL> GetAll()
        {
            return new DBHelper().GetTableFromQuery(@"
                SELECT ID, RoleName, StatusID, FormControllers FROM dbo.UserRole
                WHERE StatusID IN (1, 3) ORDER BY RoleName;").Rows.Cast<DataRow>()
                .Select(row => new UserRoleBLL {
                    ID = (int)row["ID"], RoleName = (string)row["RoleName"],
                    StatusID = Convert.ToInt32(row["StatusID"]),
                    FormControllers = row.Field<string>("FormControllers")
                }).ToList();
        }

        public int Save(UserRoleBLL role)
        {
            return UserRepository.Run(@"
                SET XACT_ABORT ON;
                BEGIN TRAN;
                IF EXISTS (SELECT 1 FROM dbo.UserRole WITH (UPDLOCK,HOLDLOCK) WHERE RoleName=@Name AND ID<>@ID)
                BEGIN
                    ROLLBACK;
                    SELECT 0;
                    RETURN;
                END;
                DECLARE @Affected int;
                IF @ID=0
                BEGIN
                    INSERT dbo.UserRole (RoleName, StatusID, CreatedDate, CreatedBy, FormControllers)
                    VALUES (@Name, 1, GETDATE(), @By, @Forms);
                    SET @Affected=@@ROWCOUNT;
                END
                ELSE
                BEGIN
                    UPDATE dbo.UserRole SET RoleName=@Name, FormControllers=@Forms
                    WHERE ID=@ID AND StatusID=1 AND RoleName<>N'Administrator'
                      AND (FormControllers IS NOT NULL OR RoleName=@Name);
                    SET @Affected=@@ROWCOUNT;
                END;
                COMMIT;
                SELECT @Affected;",
                new SqlParameter("@ID", role.ID), UserRepository.Text("@Name", role.RoleName, 100),
                UserRepository.Text("@By", role.CreatedBy), UserRepository.Text("@Forms", role.FormControllers));
        }

        public int Delete(int id)
        {
            return UserRepository.Run(@"
                SET XACT_ABORT ON;
                BEGIN TRAN;
                UPDATE dbo.UserRole WITH (UPDLOCK, HOLDLOCK)
                SET StatusID=3 WHERE ID=@ID AND StatusID=1 AND RoleName<>N'Administrator'
                    AND NOT EXISTS (SELECT 1 FROM dbo.[User] WHERE RoleID=@ID AND StatusID=1);
                DECLARE @Affected int=@@ROWCOUNT;
                COMMIT;
                SELECT @Affected;", new SqlParameter("@ID", id));
        }
    }
}
