// Controllers/HomeController.cs
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Mvc;
using StudentAccounting.Models;

namespace WebApplication3.Controllers   // <-- keep your project's namespace
{
    public class HomeController : Controller
    {
        private static string ConnStr => ConfigurationManager.ConnectionStrings["StudentAccountingDB"].ConnectionString;

        private bool IsAuthorized(string requiredRole) =>
            Session["Role"] != null && Session["Role"].ToString() == requiredRole;

        private string CurrentUsername => Session["Username"]?.ToString();

        // ── MAIN PAGE ──
        public ActionResult Index() => View();

        // ── LOGIN ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(string username, string password, string rolePage)
        {
            using (SqlConnection conn = new SqlConnection(ConnStr))
            using (SqlCommand cmd = new SqlCommand("SELECT Role FROM Users WHERE Username = @user AND Password = @pass", conn))
            {
                cmd.Parameters.AddWithValue("@user", username);
                cmd.Parameters.AddWithValue("@pass", password);
                conn.Open();
                string role = cmd.ExecuteScalar() as string;
                if (role == null || role != rolePage)
                {
                    TempData["Error"] = "Invalid credentials.";
                    return RedirectToAction("Index");
                }
                Session["Username"] = username;
                Session["Role"] = role;
                return RedirectToAction("Index");
            }
        }

        // ── LOGOUT ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            Session.Abandon();
            return RedirectToAction("Index");
        }

        // ── DASHBOARD COUNTS ──
        public ActionResult DashboardCounts()
        {
            if (!IsAuthorized("Admin") && !IsAuthorized("Student"))
                return Content("Unauthorized");

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                int students = (int)new SqlCommand("SELECT COUNT(*) FROM Students", conn).ExecuteScalar();
                int courses = (int)new SqlCommand("SELECT COUNT(*) FROM Courses", conn).ExecuteScalar();
                int accounts = (int)new SqlCommand("SELECT COUNT(*) FROM Accounts", conn).ExecuteScalar();
                int scholarships = (int)new SqlCommand("SELECT COUNT(*) FROM Scholarships", conn).ExecuteScalar();

                string role = Session["Role"]?.ToString();
                if (role == "Student" && Session["Username"] != null)
                {
                    string studentNumber = Session["Username"].ToString();
                    string cidQ = @"SELECT cs.CourseId FROM CourseStudents cs
                                     JOIN Students s ON cs.StudentId = s.StudentId
                                     WHERE s.StudentNumber = @num";
                    SqlCommand cidCmd = new SqlCommand(cidQ, conn);
                    cidCmd.Parameters.AddWithValue("@num", studentNumber);
                    object cid = cidCmd.ExecuteScalar();
                    if (cid != null)
                    {
                        // fixed: use parameterized query instead of string interpolation
                        SqlCommand countCmd = new SqlCommand("SELECT COUNT(DISTINCT s.StudentId) FROM Students s JOIN CourseStudents cs ON s.StudentId = cs.StudentId WHERE cs.CourseId = @cid", conn);
                        countCmd.Parameters.AddWithValue("@cid", (int)cid);
                        students = (int)countCmd.ExecuteScalar();
                    }
                    else
                        students = 0;

                    string schQ = @"SELECT COUNT(*) FROM Scholarships sc
                                    JOIN Students s ON sc.StudentId = s.StudentId
                                    WHERE s.StudentNumber = @num";
                    SqlCommand schCmd = new SqlCommand(schQ, conn);
                    schCmd.Parameters.AddWithValue("@num", studentNumber);
                    scholarships = (int)schCmd.ExecuteScalar() > 0 ? 1 : 0;
                }

                return PartialView("_DashboardCounts", new DashboardCountsViewModel
                {
                    Students = students,
                    Courses = courses,
                    Accounts = accounts,
                    Scholarships = scholarships,
                    Role = role
                });
            }
        }

        // ── STUDENT PARTIALS ──
        public ActionResult StudentCoursesPartial()
        {
            if (!IsAuthorized("Student")) return Content("Unauthorized");
            string num = CurrentUsername;
            var model = new List<StudentCourseViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand(@"SELECT c.CourseId, c.CourseName FROM Courses c
                    JOIN CourseStudents cs ON c.CourseId = cs.CourseId
                    JOIN Students s ON cs.StudentId = s.StudentId
                    WHERE s.StudentNumber = @num", conn);
                cmd.Parameters.AddWithValue("@num", num);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                foreach (DataRow row in dt.Rows)
                {
                    int cid = Convert.ToInt32(row["CourseId"]);
                    var subs = new List<string>();
                    SqlCommand subCmd = new SqlCommand("SELECT SubjectName FROM Subjects WHERE CourseId = @cid", conn);
                    subCmd.Parameters.AddWithValue("@cid", cid);
                    using (var dr = subCmd.ExecuteReader())
                        while (dr.Read()) subs.Add(dr.GetString(0));
                    model.Add(new StudentCourseViewModel { CourseId = cid, CourseName = row["CourseName"].ToString(), Subjects = subs });
                }
            }
            return PartialView("_StudentCourses", model);
        }

        public ActionResult StudentFeesPartial()
        {
            if (!IsAuthorized("Student")) return Content("Unauthorized");
            string num = CurrentUsername;
            var model = new List<StudentFeeViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand(@"SELECT f.Prelim, f.Midterm, f.SemiFinal, f.Final, f.Final AS Total
                    FROM Fees f JOIN Students s ON f.StudentId = s.StudentId
                    WHERE s.StudentNumber = @num ORDER BY f.FeeId DESC", conn);
                cmd.Parameters.AddWithValue("@num", num);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                model = dt.AsEnumerable().Select(r => new StudentFeeViewModel
                {
                    Prelim = Convert.ToDecimal(r["Prelim"]),
                    Midterm = Convert.ToDecimal(r["Midterm"]),
                    SemiFinal = Convert.ToDecimal(r["SemiFinal"]),
                    Final = Convert.ToDecimal(r["Final"]),
                    Total = Convert.ToDecimal(r["Total"])
                }).ToList();
            }
            return PartialView("_StudentFees", model);
        }

        public ActionResult StudentScholarshipsPartial()
        {
            if (!IsAuthorized("Student")) return Content("Unauthorized");
            string num = CurrentUsername;

            var model = new List<StudentScholarshipViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand(@"SELECT sc.ScholarshipId, sc.ScholarshipName, sc.Amount
            FROM Scholarships sc JOIN Students s ON sc.StudentId = s.StudentId
            WHERE s.StudentNumber = @num", conn);
                cmd.Parameters.AddWithValue("@num", num);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                model = dt.AsEnumerable().Select(r => new StudentScholarshipViewModel
                {
                    ScholarshipId = Convert.ToInt32(r["ScholarshipId"]),
                    ScholarshipName = r["ScholarshipName"].ToString(),
                    Amount = Convert.ToDecimal(r["Amount"])
                }).ToList();
            }
            return PartialView("_StudentScholarship", model);   // note: your file is named _StudentScholarship.cshtml
        }


        public ActionResult StudentLedgerDetailPartial()
        {
            if (!IsAuthorized("Student")) return Content("Unauthorized");
            string num = CurrentUsername;   // the student's StudentNumber

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // get internal StudentId
                SqlCommand sidCmd = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                sidCmd.Parameters.AddWithValue("@num", num);
                int sid = Convert.ToInt32(sidCmd.ExecuteScalar());

                DataTable trans = new DataTable();
                SqlCommand tCmd = new SqlCommand("SELECT Type, Amount, Description, Date, PaymentPeriod FROM Transactions WHERE StudentId = @sid ORDER BY Date", conn);
                tCmd.Parameters.AddWithValue("@sid", sid);
                new SqlDataAdapter(tCmd).Fill(trans);

                var model = new StudentLedgerDetailViewModel { Transactions = new List<TransactionViewModel>() };
                foreach (DataRow r in trans.Rows)
                {
                    decimal amt = Convert.ToDecimal(r["Amount"]);
                    switch (r["Type"].ToString())
                    {
                        case "Charge": model.TotalCharge += amt; break;
                        case "Payment": model.TotalPayment += amt; break;
                        case "Discount": model.TotalDiscount += amt; break;
                        case "Refund": model.TotalRefund += amt; break;
                    }
                    model.Transactions.Add(new TransactionViewModel
                    {
                        Type = r["Type"].ToString(),
                        Amount = amt,
                        Description = r["Description"].ToString(),
                        Date = Convert.ToDateTime(r["Date"]).ToString("yyyy-MM-dd"),
                        Period = r["PaymentPeriod"] == DBNull.Value ? "" : r["PaymentPeriod"].ToString()
                    });
                }
                model.Balance = model.TotalCharge - model.TotalPayment - model.TotalDiscount - model.TotalRefund;
                return PartialView("_StudentLedger", model);   // note: your file is named _StudentLedger.cshtml
            }
        }

        // ── ADMIN PARTIALS ──
        public ActionResult AdminLedgerPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            var model = new List<AdminLedgerViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand(@"SELECT s.FullName,
                    ISNULL((SELECT SUM(Amount) FROM Transactions WHERE StudentId = s.StudentId AND Type='Charge'),0) AS Charges,
                    ISNULL((SELECT SUM(Amount) FROM Transactions WHERE StudentId = s.StudentId AND Type='Payment'),0) AS Payments,
                    ISNULL((SELECT SUM(Amount) FROM Transactions WHERE StudentId = s.StudentId AND Type='Discount'),0) AS Discounts,
                    ISNULL((SELECT SUM(Amount) FROM Transactions WHERE StudentId = s.StudentId AND Type='Refund'),0) AS Refunds
                    FROM Students s", conn);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                model = dt.AsEnumerable().Select(r => new AdminLedgerViewModel
                {
                    StudentName = r["FullName"].ToString(),
                    Charges = Convert.ToDecimal(r["Charges"]),
                    Payments = Convert.ToDecimal(r["Payments"]),
                    Discounts = Convert.ToDecimal(r["Discounts"]),
                    Refunds = Convert.ToDecimal(r["Refunds"]),
                    Balance = Convert.ToDecimal(r["Charges"]) - Convert.ToDecimal(r["Payments"])
                              - Convert.ToDecimal(r["Discounts"]) - Convert.ToDecimal(r["Refunds"])
                }).ToList();
            }
            return PartialView("_AdminLedger", model);
        }

        public ActionResult ManageCoursesPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            var model = new List<CourseViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("SELECT CourseId, CourseName FROM Courses", conn);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                model = dt.AsEnumerable().Select(r => new CourseViewModel
                {
                    CourseId = Convert.ToInt32(r["CourseId"]),
                    CourseName = r["CourseName"].ToString()
                }).ToList();
            }
            return PartialView("_ManageCourses", model);
        }

        public ActionResult FeeAssessmentPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Students = GetStudentSelectList();
            return PartialView("_FeeAssessment");
        }

        public ActionResult UserManagementPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            return PartialView("_UserManagement");
        }

        public ActionResult StudentListPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            var model = new List<StudentListViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand cmd = new SqlCommand("SELECT StudentNumber, FullName FROM Students", conn);
                DataTable dt = new DataTable();
                new SqlDataAdapter(cmd).Fill(dt);
                model = dt.AsEnumerable().Select(r => new StudentListViewModel
                {
                    StudentNumber = r["StudentNumber"].ToString(),
                    FullName = r["FullName"].ToString()
                }).ToList();
            }
            return PartialView("_StudentList", model);
        }

        public ActionResult DeleteStudentPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            return PartialView("_DeleteStudent");
        }

        public ActionResult CourseFeesPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Courses = GetCourseSelectList();
            var fees = GetCourseFeesList();
            return PartialView("_CourseFees", fees);
        }

        public ActionResult ScholarshipManagementPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Students = GetStudentSelectList();
            var scholarships = GetAllScholarshipsList();
            return PartialView("_ScholarshipManagement", scholarships);
        }

        public ActionResult DiscountManagementPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Students = GetStudentSelectList();
            var discounts = GetAllDiscountsList();
            return PartialView("_DiscountManagement", discounts);
        }

        public ActionResult CourseSubjectsPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Courses = GetCourseSelectList();
            return PartialView("_CourseSubjects");
        }

        public ActionResult AssignScholarshipPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Students = GetStudentSelectList();
            return PartialView("_AssignScholarship");
        }

        public ActionResult EnrollStudentPartial()
        {
            if (!IsAuthorized("Admin")) return Content("Unauthorized");
            ViewBag.Students = GetStudentSelectList();
            ViewBag.Courses = GetCourseSelectList();
            return PartialView("_EnrollStudent");
        }

        // ── CRUD: Courses ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult CreateCourse(string courseName)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (SqlCommand checkCmd = new SqlCommand("SELECT COUNT(*) FROM Courses WHERE CourseName = @name", conn))
                {
                    checkCmd.Parameters.AddWithValue("@name", courseName);
                    if ((int)checkCmd.ExecuteScalar() > 0)
                        return Json(new { success = false, message = "Course already exists" });
                }
                using (SqlCommand insertCmd = new SqlCommand("INSERT INTO Courses (CourseName) VALUES (@name)", conn))
                {
                    insertCmd.Parameters.AddWithValue("@name", courseName);
                    insertCmd.ExecuteNonQuery();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult UpdateCourse(int courseId, string newName)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand("UPDATE Courses SET CourseName = @name WHERE CourseId = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@name", newName);
                    cmd.Parameters.AddWithValue("@id", courseId);
                    cmd.ExecuteNonQuery();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteCourse(int courseId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // delete dependencies first
                new SqlCommand("DELETE FROM Subjects WHERE CourseId = @id", conn).AddWithValue("@id", courseId).ExecuteNonQuery();
                new SqlCommand("DELETE FROM CourseStudents WHERE CourseId = @id", conn).AddWithValue("@id", courseId).ExecuteNonQuery();
                new SqlCommand("DELETE FROM CourseFees WHERE CourseId = @id", conn).AddWithValue("@id", courseId).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Courses WHERE CourseId = @id", conn).AddWithValue("@id", courseId).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        // ── CRUD: Students ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult CreateStudent(string studentId, string password, string fullName, int units,
                                        DateTime? enrollmentDate, string gender, int yearLevel,
                                        string email, string contactNumber)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            if (string.IsNullOrWhiteSpace(studentId) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fullName))
                return Json(new { success = false, message = "Student ID, password, and full name are required" });
            // email & phone validation same as original
            if (!string.IsNullOrEmpty(email) && !Regex.IsMatch(email, @"^[^@\s]+@([^@\s]+\.)+[^@\s]+$"))
                return Json(new { success = false, message = "Invalid email format" });
            if (!string.IsNullOrEmpty(contactNumber) && !Regex.IsMatch(contactNumber, @"^(09\d{9}|\d{2,4}-\d{5,8})$"))
                return Json(new { success = false, message = "Invalid phone number format" });

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlTransaction tran = conn.BeginTransaction();
                try
                {
                    // check duplicate
                    SqlCommand checkCmd = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Username = @num", conn, tran);
                    checkCmd.Parameters.AddWithValue("@num", studentId);
                    if ((int)checkCmd.ExecuteScalar() > 0)
                    {
                        tran.Rollback();
                        return Json(new { success = false, message = "A student with this ID already exists" });
                    }

                    new SqlCommand("INSERT INTO Users (Username, Password, Role) VALUES (@num, @pass, 'Student')", conn, tran)
                        .AddWithValue("@num", studentId).AddWithValue("@pass", password).ExecuteNonQuery();

                    SqlCommand studentCmd = new SqlCommand(@"INSERT INTO Students (StudentNumber, FullName, Units, EnrollmentDate, Gender, YearLevel, Email, ContactNumber)
                        VALUES (@num, @name, @units, @enrollDate, @gender, @yearLevel, @email, @contact)", conn, tran);
                    studentCmd.Parameters.AddWithValue("@num", studentId);
                    studentCmd.Parameters.AddWithValue("@name", fullName);
                    studentCmd.Parameters.AddWithValue("@units", units);
                    studentCmd.Parameters.AddWithValue("@enrollDate", (object)enrollmentDate ?? DBNull.Value);
                    studentCmd.Parameters.AddWithValue("@gender", (object)gender ?? DBNull.Value);
                    studentCmd.Parameters.AddWithValue("@yearLevel", yearLevel);
                    studentCmd.Parameters.AddWithValue("@email", (object)email ?? DBNull.Value);
                    studentCmd.Parameters.AddWithValue("@contact", (object)contactNumber ?? DBNull.Value);
                    studentCmd.ExecuteNonQuery();

                    // get new student ID
                    SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn, tran);
                    getId.Parameters.AddWithValue("@num", studentId);
                    int sid = Convert.ToInt32(getId.ExecuteScalar());

                    new SqlCommand("INSERT INTO Accounts (StudentId, Total, Paid) VALUES (@sid, 0, 0)", conn, tran)
                        .AddWithValue("@sid", sid).ExecuteNonQuery();

                    tran.Commit();
                    return Json(new { success = true });
                }
                catch (Exception)
                {
                    try { tran.Rollback(); } catch { }
                    return Json(new { success = false, message = "An error occurred while creating student." });
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteStudent(string studentId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getId.Parameters.AddWithValue("@num", studentId);
                object obj = getId.ExecuteScalar();
                if (obj == null) return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(obj);

                // delete dependencies
                new SqlCommand("DELETE FROM CourseStudents WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Scholarships WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Fees WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Discounts WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Transactions WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Accounts WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Users WHERE Username = @num", conn).AddWithValue("@num", studentId).ExecuteNonQuery();
                new SqlCommand("DELETE FROM Students WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();

                return Json(new { success = true });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult UpdateStudentUnits(string studentId, int units)
        {
            if (!IsAuthorized("Admin"))
                return Json(new { success = false, message = "Unauthorized" });

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();

                // Get the internal StudentId
                SqlCommand getStud = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getStud.Parameters.AddWithValue("@num", studentId);
                object sidObj = getStud.ExecuteScalar();
                if (sidObj == null)
                    return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(sidObj);

                // 1. Update the units
                using (SqlCommand upd = new SqlCommand("UPDATE Students SET Units = @units WHERE StudentNumber = @num", conn))
                {
                    upd.Parameters.AddWithValue("@units", units);
                    upd.Parameters.AddWithValue("@num", studentId);
                    int rows = upd.ExecuteNonQuery();
                    if (rows == 0)
                        return Json(new { success = false, message = "Student not found" });
                }

                // 2. Auto‑recalculate fees if the student is enrolled in a course with fee settings
                int? courseId = null;
                using (SqlCommand courseCmd = new SqlCommand(
                    "SELECT CourseId FROM CourseStudents WHERE StudentId = @sid", conn))
                {
                    courseCmd.Parameters.AddWithValue("@sid", sid);
                    object cidObj = courseCmd.ExecuteScalar();
                    if (cidObj != null) courseId = Convert.ToInt32(cidObj);
                }

                if (courseId.HasValue)
                {
                    decimal? tuitionPerUnit = null;
                    decimal regFee = 0, miscFee = 0, labFee = 0;

                    using (SqlCommand feeCmd = new SqlCommand(
                        "SELECT TOP 1 TuitionPerUnit, RegistrationFee, MiscFee, LabFee FROM CourseFees WHERE CourseId = @cid ORDER BY SchoolYear DESC", conn))
                    {
                        feeCmd.Parameters.AddWithValue("@cid", courseId.Value);
                        using (var dr = feeCmd.ExecuteReader())
                        {
                            if (dr.Read())
                            {
                                tuitionPerUnit = dr.IsDBNull(0) ? (decimal?)null : dr.GetDecimal(0);
                                regFee = dr.GetDecimal(1);
                                miscFee = dr.GetDecimal(2);
                                labFee = dr.GetDecimal(3);
                            }
                        }
                    }

                    if (tuitionPerUnit.HasValue)
                    {
                        decimal gross = tuitionPerUnit.Value * units + regFee + miscFee + labFee;

                        // Total scholarships
                        decimal totalScholar = 0;
                        using (SqlCommand schCmd = new SqlCommand(
                            "SELECT ISNULL(SUM(Amount),0) FROM Scholarships WHERE StudentId = @sid", conn))
                        {
                            schCmd.Parameters.AddWithValue("@sid", sid);
                            totalScholar = (decimal)schCmd.ExecuteScalar();
                        }

                        decimal net = gross - totalScholar;
                        if (net < 0) net = 0;

                        // Remove old fee records and charge transactions for this student
                        new SqlCommand("DELETE FROM Fees WHERE StudentId = @sid", conn)
                            .AddWithValue("@sid", sid).ExecuteNonQuery();
                        new SqlCommand("DELETE FROM Transactions WHERE StudentId = @sid AND Type='Charge'", conn)
                            .AddWithValue("@sid", sid).ExecuteNonQuery();

                        // Insert new fee record
                        using (SqlCommand insFee = new SqlCommand(
                            "INSERT INTO Fees (StudentId, Prelim, Midterm, SemiFinal, Final) VALUES (@sid, @pre, @mid, @semi, @final)", conn))
                        {
                            insFee.Parameters.AddWithValue("@sid", sid);
                            insFee.Parameters.AddWithValue("@pre", net * 0.53m);
                            insFee.Parameters.AddWithValue("@mid", net * 0.64m);
                            insFee.Parameters.AddWithValue("@semi", net * 0.75m);
                            insFee.Parameters.AddWithValue("@final", net);
                            insFee.ExecuteNonQuery();
                        }

                        // Insert new charge transaction
                        new SqlCommand(
                            "INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@sid, 'Charge', @total, 'Tuition & fees (auto-recalculated)')", conn)
                            .AddWithValue("@sid", sid)
                            .AddWithValue("@total", gross)
                            .ExecuteNonQuery();

                        // Upsert Accounts table
                        SqlCommand accChk = new SqlCommand(
                            "SELECT COUNT(*) FROM Accounts WHERE StudentId = @sid", conn);
                        accChk.Parameters.AddWithValue("@sid", sid);
                        if ((int)accChk.ExecuteScalar() == 0)
                            new SqlCommand("INSERT INTO Accounts (StudentId, Total, Paid) VALUES (@sid, @total, 0)", conn)
                                .AddWithValue("@sid", sid).AddWithValue("@total", gross).ExecuteNonQuery();
                        else
                            new SqlCommand("UPDATE Accounts SET Total = @total WHERE StudentId = @sid", conn)
                                .AddWithValue("@total", gross).AddWithValue("@sid", sid).ExecuteNonQuery();

                        return Json(new { success = true, message = $"Units updated to {units}. Fees recalculated: Gross = {gross:F2}, Net = {net:F2}." });
                    }
                }

                // No course or fee settings – units updated without fee changes
                return Json(new { success = true, message = $"Units updated to {units}. No fee settings found, fees unchanged." });
            }
        }

        // ── Enroll Student ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult EnrollStudent(string studentId, int courseId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getId.Parameters.AddWithValue("@num", studentId);
                object obj = getId.ExecuteScalar();
                if (obj == null) return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(obj);

                new SqlCommand("DELETE FROM CourseStudents WHERE StudentId = @sid", conn).AddWithValue("@sid", sid).ExecuteNonQuery();
                new SqlCommand("INSERT INTO CourseStudents (StudentId, CourseId) VALUES (@sid, @cid)", conn).AddWithValue("@sid", sid).AddWithValue("@cid", courseId).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        // ── Save Fees (Assessment) ──
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult SaveFees(string studentId, decimal? grossTotal)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // Get student internal id
                SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getId.Parameters.AddWithValue("@num", studentId);
                object sidObj = getId.ExecuteScalar();
                if (sidObj == null) return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(sidObj);

                if (!grossTotal.HasValue || grossTotal.Value <= 0)
                    return Json(new { success = false, message = "Gross total must be greater than zero." });

                decimal gross = grossTotal.Value;

                // Total scholarships for net calculation
                SqlCommand scholarCmd = new SqlCommand("SELECT ISNULL(SUM(Amount),0) FROM Scholarships WHERE StudentId = @sid", conn);
                scholarCmd.Parameters.AddWithValue("@sid", sid);
                decimal totalScholar = (decimal)scholarCmd.ExecuteScalar();
                decimal net = gross - totalScholar;
                if (net < 0) net = 0;

                // Upsert account with gross total
                SqlCommand accChk = new SqlCommand("SELECT COUNT(*) FROM Accounts WHERE StudentId = @sid", conn);
                accChk.Parameters.AddWithValue("@sid", sid);
                if ((int)accChk.ExecuteScalar() == 0)
                    new SqlCommand("INSERT INTO Accounts (StudentId, Total, Paid) VALUES (@sid, @total, 0)", conn)
                        .AddWithValue("@sid", sid).AddWithValue("@total", gross).ExecuteNonQuery();
                else
                    new SqlCommand("UPDATE Accounts SET Total = @total WHERE StudentId = @sid", conn)
                        .AddWithValue("@total", gross).AddWithValue("@sid", sid).ExecuteNonQuery();

                // Insert fee record with net‑based periods
                new SqlCommand("INSERT INTO Fees (StudentId, Prelim, Midterm, SemiFinal, Final) VALUES (@sid, @pre, @mid, @semi, @final)", conn)
                    .AddWithValue("@sid", sid)
                    .AddWithValue("@pre", net * 0.53m)
                    .AddWithValue("@mid", net * 0.64m)
                    .AddWithValue("@semi", net * 0.75m)
                    .AddWithValue("@final", net)
                    .ExecuteNonQuery();

                // Charge transaction for gross amount
                new SqlCommand("INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@sid, 'Charge', @total, 'Tuition & fees')", conn)
                    .AddWithValue("@sid", sid).AddWithValue("@total", gross).ExecuteNonQuery();

                return Json(new { success = true });
            }
        }

        // ── Fee Breakdown (JSON) ──
        [HttpGet]
        public JsonResult GetFeeBreakdown(string studentId)
        {
            if (!IsAuthorized("Admin")) return Json("Unauthorized", JsonRequestBehavior.AllowGet);
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                string sql = @"SELECT TOP 1 s.StudentNumber, s.FullName, c.CourseName, s.Units,
                    cf.TuitionPerUnit, cf.RegistrationFee, cf.MiscFee, cf.LabFee
                    FROM Students s JOIN CourseStudents cs ON s.StudentId = cs.StudentId
                    JOIN Courses c ON cs.CourseId = c.CourseId
                    LEFT JOIN CourseFees cf ON c.CourseId = cf.CourseId
                    WHERE s.StudentNumber = @num ORDER BY cf.SchoolYear DESC";
                DataTable dt = new DataTable();
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@num", studentId);
                    new SqlDataAdapter(cmd).Fill(dt);
                }
                if (dt.Rows.Count == 0) return Json(new FeeBreakdownViewModel { success = false, message = "Student not found or not enrolled" }, JsonRequestBehavior.AllowGet);
                var row = dt.Rows[0];
                string fullName = row["FullName"].ToString(), courseName = row["CourseName"].ToString();
                int units = row["Units"] == DBNull.Value ? 0 : Convert.ToInt32(row["Units"]);
                decimal tpu = row["TuitionPerUnit"] == DBNull.Value ? 0 : Convert.ToDecimal(row["TuitionPerUnit"]);
                decimal reg = row["RegistrationFee"] == DBNull.Value ? 0 : Convert.ToDecimal(row["RegistrationFee"]);
                decimal misc = row["MiscFee"] == DBNull.Value ? 0 : Convert.ToDecimal(row["MiscFee"]);
                decimal lab = row["LabFee"] == DBNull.Value ? 0 : Convert.ToDecimal(row["LabFee"]);
                decimal tuitionTotal = tpu * units, gross = tuitionTotal + reg + misc + lab;

                DataTable scholarDt = new DataTable();
                // fixed: properly assign command and fill adapter
                using (SqlCommand scholarCmd = new SqlCommand("SELECT ScholarshipName, Amount FROM Scholarships WHERE StudentId = (SELECT StudentId FROM Students WHERE StudentNumber = @num)", conn))
                {
                    scholarCmd.Parameters.AddWithValue("@num", studentId);
                    new SqlDataAdapter(scholarCmd).Fill(scholarDt);
                }
                var scholarships = scholarDt.AsEnumerable().Select(r => new ScholarshipItem { Name = r["ScholarshipName"].ToString(), Amount = Convert.ToDecimal(r["Amount"]) }).ToList();
                decimal totalScholar = scholarships.Sum(s => s.Amount);
                decimal net = gross - totalScholar;

                return Json(new FeeBreakdownViewModel
                {
                    success = true,
                    studentNumber = studentId,
                    fullName = fullName,
                    courseName = courseName,
                    units = units,
                    tuitionTotal = tuitionTotal,
                    registrationFee = reg,
                    miscellaneousFee = misc,
                    laboratoryFee = lab,
                    grossTotal = gross,
                    scholarships = scholarships,
                    totalScholarship = totalScholar,
                    netTotal = net,
                    prelim = net * 0.53m,
                    midterm = net * 0.64m,
                    semifinal = net * 0.75m,
                    final = net
                }, JsonRequestBehavior.AllowGet);
            }
        }

        // ── Student Info (for modal) ──
        [HttpGet]
        public JsonResult GetStudentInfo(string studentId)
        {
            if (!IsAuthorized("Admin")) return Json("Unauthorized", JsonRequestBehavior.AllowGet);

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // Get student details
                string fullName; int sid; DateTime? enrollmentDate = null; string gender = null; int? yearLevel = null; string email = null; string contact = null;
                using (SqlCommand cmd = new SqlCommand(@"SELECT StudentId, FullName, EnrollmentDate, Gender, YearLevel, Email, ContactNumber
            FROM Students WHERE StudentNumber = @num", conn))
                {
                    cmd.Parameters.AddWithValue("@num", studentId);
                    using (var dr = cmd.ExecuteReader())
                    {
                        if (!dr.Read()) return Json(new { success = false, message = "Student not found" }, JsonRequestBehavior.AllowGet);
                        sid = dr.GetInt32(0);
                        fullName = dr.GetString(1);
                        if (!dr.IsDBNull(2)) enrollmentDate = dr.GetDateTime(2);
                        if (!dr.IsDBNull(3)) gender = dr.GetString(3);
                        if (!dr.IsDBNull(4)) yearLevel = dr.GetInt32(4);
                        if (!dr.IsDBNull(5)) email = dr.GetString(5);
                        if (!dr.IsDBNull(6)) contact = dr.GetString(6);
                    }
                }

                // Ledger totals
                decimal totalCharge = 0, totalPayment = 0, totalDiscount = 0, totalRefund = 0;
                using (SqlCommand tCmd = new SqlCommand("SELECT Type, Amount FROM Transactions WHERE StudentId = @sid", conn))
                {
                    tCmd.Parameters.AddWithValue("@sid", sid);
                    using (var dr = tCmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            decimal amt = dr.GetDecimal(1);
                            switch (dr.GetString(0))
                            {
                                case "Charge": totalCharge += amt; break;
                                case "Payment": totalPayment += amt; break;
                                case "Discount": totalDiscount += amt; break;
                                case "Refund": totalRefund += amt; break;
                            }
                        }
                    }
                }

                // Courses with subjects
                // Courses with subjects – no MARS needed
                var courses = new List<object>();
                DataTable courseDt = new DataTable();
                using (SqlCommand cCmd = new SqlCommand(@"SELECT c.CourseId, c.CourseName FROM Courses c
    JOIN CourseStudents cs ON c.CourseId = cs.CourseId WHERE cs.StudentId = @sid", conn))
                {
                    cCmd.Parameters.AddWithValue("@sid", sid);
                    new SqlDataAdapter(cCmd).Fill(courseDt);   // DataAdapter handles the reader internally
                }

                foreach (DataRow row in courseDt.Rows)
                {
                    int cid = Convert.ToInt32(row["CourseId"]);
                    string cname = row["CourseName"].ToString();
                    var subs = new List<string>();
                    using (SqlCommand subCmd = new SqlCommand("SELECT SubjectName FROM Subjects WHERE CourseId = @cid", conn))
                    {
                        subCmd.Parameters.AddWithValue("@cid", cid);
                        using (var sdr = subCmd.ExecuteReader())
                        {
                            while (sdr.Read()) subs.Add(sdr.GetString(0));
                        }
                    }
                    courses.Add(new { CourseId = cid, CourseName = cname, Subjects = subs });
                }

                // Fees
                var fees = new List<object>();
                using (SqlCommand fCmd = new SqlCommand("SELECT Prelim, Midterm, SemiFinal, Final FROM Fees WHERE StudentId = @sid ORDER BY FeeId DESC", conn))
                {
                    fCmd.Parameters.AddWithValue("@sid", sid);
                    using (var dr = fCmd.ExecuteReader())
                    {
                        while (dr.Read())
                            fees.Add(new
                            {
                                Prelim = dr.GetDecimal(0),
                                Midterm = dr.GetDecimal(1),
                                SemiFinal = dr.GetDecimal(2),
                                Final = dr.GetDecimal(3),
                                Total = dr.GetDecimal(3) // Final = total
                            });
                    }
                }

                // Scholarships
                var scholarships = new List<object>();
                using (SqlCommand schCmd = new SqlCommand("SELECT ScholarshipName, Amount FROM Scholarships WHERE StudentId = @sid", conn))
                {
                    schCmd.Parameters.AddWithValue("@sid", sid);
                    using (var dr = schCmd.ExecuteReader())
                        while (dr.Read()) scholarships.Add(new { ScholarshipName = dr.GetString(0), Amount = dr.GetDecimal(1) });
                }

                // Transactions
                var transactions = new List<object>();
                using (SqlCommand tCmd = new SqlCommand("SELECT Type, Amount, Description, Date, PaymentPeriod FROM Transactions WHERE StudentId = @sid ORDER BY Date DESC", conn))
                {
                    tCmd.Parameters.AddWithValue("@sid", sid);
                    using (var dr = tCmd.ExecuteReader())
                    {
                        while (dr.Read())
                            transactions.Add(new
                            {
                                Type = dr.GetString(0),
                                Amount = dr.GetDecimal(1),
                                Description = dr.GetString(2),
                                Date = dr.GetDateTime(3).ToString("yyyy-MM-dd"),
                                Period = dr.IsDBNull(4) ? "" : dr.GetString(4)
                            });
                    }
                }

                return Json(new
                {
                    success = true,
                    StudentNumber = studentId,
                    FullName = fullName,
                    EnrollmentDate = enrollmentDate?.ToString("yyyy-MM-dd"),
                    Gender = gender,
                    YearLevel = yearLevel,
                    Email = email,
                    ContactNumber = contact,
                    Ledger = new { TotalCharge = totalCharge, TotalPayment = totalPayment, TotalDiscount = totalDiscount, TotalRefund = totalRefund, Balance = totalCharge - totalPayment - totalDiscount - totalRefund },
                    Fees = fees,
                    Courses = courses,
                    Scholarships = scholarships,
                    Transactions = transactions
                }, JsonRequestBehavior.AllowGet);
            }
        }

        // ── Subjects ──
        [HttpGet]
        public JsonResult GetSubjectsByCourse(int courseId)
        {
            if (!(IsAuthorized("Admin") || IsAuthorized("Student"))) return Json("Unauthorized", JsonRequestBehavior.AllowGet);
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                // fixed: use proper SqlCommand with parameter
                using (SqlCommand subjectsCmd = new SqlCommand("SELECT SubjectId, SubjectName FROM Subjects WHERE CourseId = @cid", conn))
                {
                    subjectsCmd.Parameters.AddWithValue("@cid", courseId);
                    new SqlDataAdapter(subjectsCmd).Fill(dt);
                }
                var list = dt.AsEnumerable().Select(r => new SubjectViewModel { SubjectId = Convert.ToInt32(r["SubjectId"]), SubjectName = r["SubjectName"].ToString() }).ToList();
                return Json(list, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult AddSubject(int courseId, string subjectName)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // duplicate check
                SqlCommand check = new SqlCommand("SELECT COUNT(*) FROM Subjects WHERE CourseId = @cid AND SubjectName = @name", conn);
                check.Parameters.AddWithValue("@cid", courseId);
                check.Parameters.AddWithValue("@name", subjectName);
                if ((int)check.ExecuteScalar() > 0) return Json(new { success = false, message = "Subject already exists" });
                new SqlCommand("INSERT INTO Subjects (SubjectName, CourseId) VALUES (@name, @cid)", conn)
                    .AddWithValue("@name", subjectName).AddWithValue("@cid", courseId).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult RemoveSubject(int subjectId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                new SqlCommand("DELETE FROM Subjects WHERE SubjectId = @id", conn).AddWithValue("@id", subjectId).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult AddMultipleSubjects(int courseId, string[] subjectNames)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            int added = 0;
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                foreach (string name in subjectNames)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    // Skip duplicates
                    using (SqlCommand check = new SqlCommand("SELECT COUNT(*) FROM Subjects WHERE CourseId = @cid AND SubjectName = @name", conn))
                    {
                        check.Parameters.AddWithValue("@cid", courseId);
                        check.Parameters.AddWithValue("@name", name.Trim());
                        if ((int)check.ExecuteScalar() > 0) continue;
                    }
                    using (SqlCommand ins = new SqlCommand("INSERT INTO Subjects (SubjectName, CourseId) VALUES (@name, @cid)", conn))
                    {
                        ins.Parameters.AddWithValue("@name", name.Trim());
                        ins.Parameters.AddWithValue("@cid", courseId);
                        ins.ExecuteNonQuery();
                        added++;
                    }
                }
            }
            return Json(new { success = true, message = $"{added} subject(s) added." });
        }

        // ── Course Fees ──
        public JsonResult GetCourseFees()
        {
            if (!IsAuthorized("Admin")) return Json("Unauthorized", JsonRequestBehavior.AllowGet);
            return Json(GetCourseFeesList(), JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult SaveCourseFee(int courseId, string schoolYear, decimal tuitionPerUnit, decimal regFee, decimal miscFee, decimal labFee)
        {
            if (!IsAuthorized("Admin"))
                return Json(new { success = false, message = "Unauthorized" });

            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                // Check for duplicate
                using (SqlCommand dup = new SqlCommand("SELECT COUNT(*) FROM CourseFees WHERE CourseId = @cid AND SchoolYear = @year", conn))
                {
                    dup.Parameters.AddWithValue("@cid", courseId);
                    dup.Parameters.AddWithValue("@year", schoolYear);
                    if ((int)dup.ExecuteScalar() > 0)
                        return Json(new { success = false, message = "Fee setting already exists for this course and school year." });
                }

                using (SqlCommand cmd = new SqlCommand(
                    "INSERT INTO CourseFees (CourseId, SchoolYear, TuitionPerUnit, RegistrationFee, MiscFee, LabFee) " +
                    "VALUES (@cid, @year, @tpu, @reg, @misc, @lab)", conn))
                {
                    cmd.Parameters.AddWithValue("@cid", courseId);
                    cmd.Parameters.AddWithValue("@year", schoolYear);
                    cmd.Parameters.AddWithValue("@tpu", tuitionPerUnit);
                    cmd.Parameters.AddWithValue("@reg", regFee);
                    cmd.Parameters.AddWithValue("@misc", miscFee);
                    cmd.Parameters.AddWithValue("@lab", labFee);
                    cmd.ExecuteNonQuery();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteCourseFee(int courseFeeId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                new SqlCommand("DELETE FROM CourseFees WHERE CourseFeeId = @id", conn).AddWithValue("@id", courseFeeId).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        // ── Scholarships ──
        public JsonResult GetAllScholarships() => IsAuthorized("Admin") ? Json(GetAllScholarshipsList(), JsonRequestBehavior.AllowGet) : Json("Unauthorized", JsonRequestBehavior.AllowGet);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult AssignScholarship(string studentId, string scholarshipName, decimal amount)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getId.Parameters.AddWithValue("@num", studentId);
                object obj = getId.ExecuteScalar();
                if (obj == null) return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(obj);

                new SqlCommand("INSERT INTO Scholarships (StudentId, ScholarshipName, Amount) VALUES (@sid, @name, @amt)", conn)
                    .AddWithValue("@sid", sid).AddWithValue("@name", scholarshipName).AddWithValue("@amt", amount).ExecuteNonQuery();
                new SqlCommand("INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@sid, 'Discount', @amt, @desc)", conn)
                    .AddWithValue("@sid", sid).AddWithValue("@amt", amount).AddWithValue("@desc", "Scholarship: " + scholarshipName).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult UpdateScholarship(int scholarshipId, string name, decimal amount, string studentId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlTransaction tran = conn.BeginTransaction();
                try
                {
                    int oldSid = 0; string oldName = ""; decimal oldAmt = 0;
                    SqlCommand getOld = new SqlCommand("SELECT StudentId, ScholarshipName, Amount FROM Scholarships WHERE ScholarshipId = @id", conn, tran);
                    getOld.Parameters.AddWithValue("@id", scholarshipId);
                    using (var dr = getOld.ExecuteReader())
                    {
                        if (!dr.Read()) { tran.Rollback(); return Json(new { success = false, message = "Scholarship not found" }); }
                        oldSid = dr.GetInt32(0); oldName = dr.GetString(1); oldAmt = dr.GetDecimal(2);
                    }
                    // update
                    new SqlCommand("UPDATE Scholarships SET ScholarshipName = @n, Amount = @a WHERE ScholarshipId = @id", conn, tran)
                        .AddWithValue("@n", name).AddWithValue("@a", amount).AddWithValue("@id", scholarshipId).ExecuteNonQuery();
                    // change student if needed
                    int newSid = oldSid;
                    if (!string.IsNullOrEmpty(studentId))
                    {
                        SqlCommand getNew = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn, tran);
                        getNew.Parameters.AddWithValue("@num", studentId);
                        object nobj = getNew.ExecuteScalar();
                        if (nobj != null) newSid = Convert.ToInt32(nobj);
                    }
                    // remove old transaction
                    new SqlCommand("DELETE FROM Transactions WHERE StudentId = @s AND Type='Discount' AND Description=@d AND Amount=@a", conn, tran)
                        .AddWithValue("@s", oldSid).AddWithValue("@d", "Scholarship: " + oldName).AddWithValue("@a", oldAmt).ExecuteNonQuery();
                    // insert new transaction
                    new SqlCommand("INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@s, 'Discount', @a, @d)", conn, tran)
                        .AddWithValue("@s", newSid).AddWithValue("@a", amount).AddWithValue("@d", "Scholarship: " + name).ExecuteNonQuery();
                    // change student foreign key
                    if (newSid != oldSid)
                        new SqlCommand("UPDATE Scholarships SET StudentId = @s WHERE ScholarshipId = @id", conn, tran)
                            .AddWithValue("@s", newSid).AddWithValue("@id", scholarshipId).ExecuteNonQuery();
                    tran.Commit();
                    return Json(new { success = true });
                }
                catch (Exception)
                {
                    try { tran.Rollback(); } catch { }
                    return Json(new { success = false, message = "Update failed." });
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteScholarship(int scholarshipId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlTransaction tran = conn.BeginTransaction();
                try
                {
                    int sid = 0; decimal amt = 0; string name = "";
                    SqlCommand getInfo = new SqlCommand("SELECT StudentId, ScholarshipName, Amount FROM Scholarships WHERE ScholarshipId = @id", conn, tran);
                    getInfo.Parameters.AddWithValue("@id", scholarshipId);
                    using (var dr = getInfo.ExecuteReader())
                        if (dr.Read()) { sid = dr.GetInt32(0); name = dr.GetString(1); amt = dr.GetDecimal(2); }

                    new SqlCommand("DELETE FROM Scholarships WHERE ScholarshipId = @id", conn, tran)
                        .AddWithValue("@id", scholarshipId).ExecuteNonQuery();

                    if (sid > 0)
                        new SqlCommand("DELETE FROM Transactions WHERE StudentId = @s AND Type = 'Discount' AND Description = @d AND Amount = @a", conn, tran)
                            .AddWithValue("@s", sid).AddWithValue("@d", "Scholarship: " + name).AddWithValue("@a", amt).ExecuteNonQuery();

                    tran.Commit();
                    return Json(new { success = true });
                }
                catch (Exception)
                {
                    try { tran.Rollback(); } catch { }
                    return Json(new { success = false, message = "Delete failed." });
                }
            }
        }

        // ── Discounts ──
        public JsonResult GetAllDiscounts() => IsAuthorized("Admin") ? Json(GetAllDiscountsList(), JsonRequestBehavior.AllowGet) : Json("Unauthorized", JsonRequestBehavior.AllowGet);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult CreateDiscount(string studentId, string description, decimal amount)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlCommand getId = new SqlCommand("SELECT StudentId FROM Students WHERE StudentNumber = @num", conn);
                getId.Parameters.AddWithValue("@num", studentId);
                object obj = getId.ExecuteScalar();
                if (obj == null) return Json(new { success = false, message = "Student not found" });
                int sid = Convert.ToInt32(obj);

                new SqlCommand("INSERT INTO Discounts (StudentId, Description, Amount) VALUES (@sid, @desc, @amt)", conn)
                    .AddWithValue("@sid", sid).AddWithValue("@desc", description).AddWithValue("@amt", amount).ExecuteNonQuery();
                new SqlCommand("INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@sid, 'Discount', @amt, @desc)", conn)
                    .AddWithValue("@sid", sid).AddWithValue("@amt", amount).AddWithValue("@desc", description).ExecuteNonQuery();
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult UpdateDiscount(int discountId, string description, decimal amount)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlTransaction tran = conn.BeginTransaction();
                try
                {
                    int oldSid = 0; string oldDesc = ""; decimal oldAmt = 0;
                    SqlCommand getOld = new SqlCommand("SELECT StudentId, Description, Amount FROM Discounts WHERE DiscountId = @id", conn, tran);
                    getOld.Parameters.AddWithValue("@id", discountId);
                    using (var dr = getOld.ExecuteReader())
                    {
                        if (!dr.Read()) { tran.Rollback(); return Json(new { success = false, message = "Discount not found" }); }
                        oldSid = dr.GetInt32(0); oldDesc = dr.GetString(1); oldAmt = dr.GetDecimal(2);
                    }
                    new SqlCommand("UPDATE Discounts SET Description = @desc, Amount = @amt WHERE DiscountId = @id", conn, tran)
                        .AddWithValue("@desc", description).AddWithValue("@amt", amount).AddWithValue("@id", discountId).ExecuteNonQuery();
                    new SqlCommand("DELETE FROM Transactions WHERE StudentId = @s AND Type = 'Discount' AND Description = @d AND Amount = @a", conn, tran)
                        .AddWithValue("@s", oldSid).AddWithValue("@d", oldDesc).AddWithValue("@a", oldAmt).ExecuteNonQuery();
                    new SqlCommand("INSERT INTO Transactions (StudentId, Type, Amount, Description) VALUES (@s, 'Discount', @a, @d)", conn, tran)
                        .AddWithValue("@s", oldSid).AddWithValue("@a", amount).AddWithValue("@d", description).ExecuteNonQuery();
                    tran.Commit();
                    return Json(new { success = true });
                }
                catch (Exception)
                {
                    try { tran.Rollback(); } catch { }
                    return Json(new { success = false, message = "Update failed. Please try again." });
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult DeleteDiscount(int discountId)
        {
            if (!IsAuthorized("Admin")) return Json(new { success = false, message = "Unauthorized" });
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                SqlTransaction tran = conn.BeginTransaction();
                try
                {
                    int sid = 0; decimal amt = 0; string desc = "";
                    SqlCommand getInfo = new SqlCommand("SELECT StudentId, Amount, Description FROM Discounts WHERE DiscountId = @id", conn, tran);
                    getInfo.Parameters.AddWithValue("@id", discountId);
                    using (var dr = getInfo.ExecuteReader())
                        if (dr.Read()) { sid = dr.GetInt32(0); amt = dr.GetDecimal(1); desc = dr.GetString(2); }

                    new SqlCommand("DELETE FROM Discounts WHERE DiscountId = @id", conn, tran)
                        .AddWithValue("@id", discountId).ExecuteNonQuery();

                    if (sid > 0)
                        new SqlCommand("DELETE TOP (1) FROM Transactions WHERE StudentId = @sid AND Type = 'Discount' AND Amount = @amt AND Description = @desc", conn, tran)
                            .AddWithValue("@sid", sid).AddWithValue("@amt", amt).AddWithValue("@desc", desc).ExecuteNonQuery();

                    tran.Commit();
                    return Json(new { success = true });
                }
                catch (Exception)
                {
                    try { tran.Rollback(); } catch { }
                    return Json(new { success = false, message = "Delete failed." });
                }
            }
        }
        public ActionResult TestDb()
        {
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                return Content("Connection OK");
            }
        }
        // ── HELPERS ──
        private List<SelectListItem> GetStudentSelectList()
        {
            var list = new List<SelectListItem>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                new SqlDataAdapter("SELECT StudentNumber, FullName FROM Students", conn).Fill(dt);
                list = dt.AsEnumerable().Select(r => new SelectListItem { Value = r["StudentNumber"].ToString(), Text = $"{r["FullName"]} ({r["StudentNumber"]})" }).ToList();
            }
            return list;
        }

        private List<SelectListItem> GetCourseSelectList()
        {
            var list = new List<SelectListItem>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                new SqlDataAdapter("SELECT CourseId, CourseName FROM Courses", conn).Fill(dt);
                list = dt.AsEnumerable().Select(r => new SelectListItem { Value = r["CourseId"].ToString(), Text = r["CourseName"].ToString() }).ToList();
            }
            return list;
        }

        private List<CourseFeeViewModel> GetCourseFeesList()
        {
            var list = new List<CourseFeeViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                new SqlDataAdapter("SELECT cf.CourseFeeId, cf.SchoolYear, cf.TuitionPerUnit, cf.RegistrationFee, cf.MiscFee, cf.LabFee, c.CourseName FROM CourseFees cf JOIN Courses c ON cf.CourseId = c.CourseId", conn).Fill(dt);
                list = dt.AsEnumerable().Select(r => new CourseFeeViewModel
                {
                    CourseFeeId = Convert.ToInt32(r["CourseFeeId"]),
                    CourseName = r["CourseName"].ToString(),
                    SchoolYear = r["SchoolYear"].ToString(),
                    TuitionPerUnit = Convert.ToDecimal(r["TuitionPerUnit"]),
                    RegistrationFee = Convert.ToDecimal(r["RegistrationFee"]),
                    MiscFee = Convert.ToDecimal(r["MiscFee"]),
                    LabFee = Convert.ToDecimal(r["LabFee"])
                }).ToList();
            }
            return list;
        }

        private List<ScholarshipManagementViewModel> GetAllScholarshipsList()
        {
            var list = new List<ScholarshipManagementViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                new SqlDataAdapter("SELECT sc.ScholarshipId, sc.ScholarshipName, sc.Amount, s.FullName, s.StudentNumber FROM Scholarships sc JOIN Students s ON sc.StudentId = s.StudentId", conn).Fill(dt);
                list = dt.AsEnumerable().Select(r => new ScholarshipManagementViewModel
                {
                    ScholarshipId = Convert.ToInt32(r["ScholarshipId"]),
                    ScholarshipName = r["ScholarshipName"].ToString(),
                    Amount = Convert.ToDecimal(r["Amount"]),
                    StudentName = r["FullName"].ToString(),
                    StudentNumber = r["StudentNumber"].ToString()
                }).ToList();
            }
            return list;
        }

        private List<DiscountViewModel> GetAllDiscountsList()
        {
            var list = new List<DiscountViewModel>();
            using (SqlConnection conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                DataTable dt = new DataTable();
                new SqlDataAdapter("SELECT d.DiscountId, d.Description, d.Amount, d.Date, s.FullName, s.StudentNumber FROM Discounts d JOIN Students s ON d.StudentId = s.StudentId ORDER BY d.Date DESC", conn).Fill(dt);
                list = dt.AsEnumerable().Select(r => new DiscountViewModel
                {
                    DiscountId = Convert.ToInt32(r["DiscountId"]),
                    Description = r["Description"].ToString(),
                    Amount = Convert.ToDecimal(r["Amount"]),
                    Date = Convert.ToDateTime(r["Date"]).ToString("yyyy-MM-dd"),
                    StudentName = r["FullName"].ToString(),
                    StudentNumber = r["StudentNumber"].ToString()
                }).ToList();
            }
            return list;
        }
    }


    // Extension method for easier parameter addition
    public static class SqlExtensions
    {
        public static SqlCommand AddWithValue(this SqlCommand cmd, string parameterName, object value)
        {
            cmd.Parameters.AddWithValue(parameterName, value ?? DBNull.Value);
            return cmd;
        }

        public static SqlDataAdapter ReplaceParameter(this SqlDataAdapter adapter, string parameterName, object value)
        {
            adapter.SelectCommand.Parameters.AddWithValue(parameterName, value ?? DBNull.Value);
            return adapter;
        }
    }
}



