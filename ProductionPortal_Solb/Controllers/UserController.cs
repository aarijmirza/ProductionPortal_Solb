using BAL.Repositories;
using DAL.Models;
using System;
using System.Linq;
using System.Net.Mail;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    [Authorize(Roles = "Administrator")]
    public class UserController : Controller
    {
        private readonly UserRepository users = new UserRepository();
        private readonly UserRoleRepository roles = new UserRoleRepository();

        public ActionResult list()
        {
            ViewBag.BulkRoles = new SelectList(roles.GetAll().Where(role => role.StatusID == 1 &&
                !string.Equals(role.RoleName, "Administrator", StringComparison.OrdinalIgnoreCase)), "ID", "RoleName");
            return View(users.GetAll());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AssignRole(int[] userIds, int? roleId)
        {
            var ids = (userIds ?? new int[0]).Distinct().ToArray();
            if (ids.Length == 0 || !roleId.HasValue)
            {
                TempData["Error"] = "Select at least one user and an active role.";
                return RedirectToAction("list");
            }

            int assigned = users.AssignRole(ids, roleId.Value);
            if (assigned == ids.Length)
                TempData["Success"] = "Role assigned to " + assigned + (assigned == 1 ? " user." : " users.");
            else
                TempData["Error"] = "Role assignment failed. Select active users and an active role. Administrator accounts are protected.";

            return RedirectToAction("list");
        }


        [HttpGet]
        public ActionResult add(int? id)
        {
            var user = id.HasValue ? users.GetAll().FirstOrDefault(u => u.ID == id && u.StatusID == 1) : new UserBLL();
            return user == null ? (ActionResult)HttpNotFound() : UserForm(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Save(UserBLL user)
        {
            user.Name = (user.Name ?? "").Trim();
            user.Email = (user.Email ?? "").Trim();
            user.Password = string.IsNullOrEmpty(user.Password) ? null : user.Password;
            user.CreatedBy = User.Identity.Name;

            if (user.Name.Length == 0 || user.Name.Length > 50)
                ModelState.AddModelError("Name", "Enter a name of up to 50 characters.");
            if (user.Email.Length > 50 || !IsEmail(user.Email))
                ModelState.AddModelError("Email", "Enter a valid email address of up to 50 characters.");
            if ((user.ID == 0 && string.IsNullOrWhiteSpace(user.Password)) || (user.Password?.Length ?? 0) > 50)
                ModelState.AddModelError("Password", "Enter a password of up to 50 characters.");
            if (!roles.GetAll().Any(role => role.ID == user.RoleID && role.StatusID == 1))
                ModelState.AddModelError("RoleID", "Select an active role.");

            if (!ModelState.IsValid)
                return UserForm(user);

            if (users.Save(user) != 1)
            {
                ModelState.AddModelError("", "User could not be saved. Check for a duplicate email or a protected account.");
                return UserForm(user);
            }

            TempData["Success"] = "User saved successfully.";
            return RedirectToAction("list");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            if (users.Delete(id) == 1)
                TempData["Success"] = "User deactivated.";
            else
                TempData["Error"] = "User could not be deactivated. Administrator accounts are protected.";
            return RedirectToAction("list");
        }

        private ViewResult UserForm(UserBLL user)
        {
            user.Password = null;
            ViewBag.Role = new SelectList(roles.GetAll().Where(r => r.StatusID == 1), "ID", "RoleName", user.RoleID);
            return View("add", user);
        }

        private static bool IsEmail(string value)
        {
            try
            {
                return new MailAddress(value).Address == value;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
