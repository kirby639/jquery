// Models/ViewModels.cs
using System;
using System.Collections.Generic;

namespace StudentAccounting.Models
{

    public class DashboardCountsViewModel
    {
        public int Students { get; set; }
        public int Courses { get; set; }
        public int Accounts { get; set; }
        public int Scholarships { get; set; }
        public string Role { get; set; }
    }

    public class StudentCourseViewModel
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; }
        public List<string> Subjects { get; set; }
    }

    public class StudentFeeViewModel
    {
        public decimal Prelim { get; set; }
        public decimal Midterm { get; set; }
        public decimal SemiFinal { get; set; }
        public decimal Final { get; set; }
        public decimal Total { get; set; }
    }

    public class StudentScholarshipViewModel
    {
        public int ScholarshipId { get; set; }
        public string ScholarshipName { get; set; }
        public decimal Amount { get; set; }
    }

    public class StudentLedgerDetailViewModel
    {
        public decimal TotalCharge { get; set; }
        public decimal TotalPayment { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalRefund { get; set; }
        public decimal Balance { get; set; }
        public List<TransactionViewModel> Transactions { get; set; }
    }

    public class TransactionViewModel
    {
        public string Type { get; set; }
        public decimal Amount { get; set; }
        public string Description { get; set; }
        public string Date { get; set; }
        public string Period { get; set; }
    }

    public class AdminLedgerViewModel
    {
        public string StudentName { get; set; }
        public decimal Charges { get; set; }
        public decimal Payments { get; set; }
        public decimal Discounts { get; set; }
        public decimal Refunds { get; set; }
        public decimal Balance { get; set; }
    }

    public class CourseViewModel
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; }
    }

    public class StudentListViewModel
    {
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
    }

    public class FeeBreakdownViewModel
    {
        public bool success { get; set; } // note: keep 'success' lowercase as used in jQuery
        public string message { get; set; }
        public string studentNumber { get; set; }
        public string fullName { get; set; }
        public string courseName { get; set; }
        public int units { get; set; }
        public decimal tuitionTotal { get; set; }
        public decimal registrationFee { get; set; }
        public decimal miscellaneousFee { get; set; }
        public decimal laboratoryFee { get; set; }
        public decimal grossTotal { get; set; }
        public List<ScholarshipItem> scholarships { get; set; }
        public decimal totalScholarship { get; set; }
        public decimal netTotal { get; set; }
        public decimal prelim { get; set; }
        public decimal midterm { get; set; }
        public decimal semifinal { get; set; }
        public decimal final { get; set; }
    }

    public class ScholarshipItem
    {
        public string Name { get; set; }
        public decimal Amount { get; set; }
    }

    public class ScholarshipManagementViewModel
    {
        public int ScholarshipId { get; set; }
        public string ScholarshipName { get; set; }
        public decimal Amount { get; set; }
        public string StudentName { get; set; }
        public string StudentNumber { get; set; }
    }

    public class DiscountViewModel
    {
        public int DiscountId { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
        public string Date { get; set; }
        public string StudentName { get; set; }
        public string StudentNumber { get; set; }
    }

    public class CourseFeeViewModel
    {
        public int CourseFeeId { get; set; }
        public string CourseName { get; set; }
        public string SchoolYear { get; set; }
        public decimal TuitionPerUnit { get; set; }
        public decimal RegistrationFee { get; set; }
        public decimal MiscFee { get; set; }
        public decimal LabFee { get; set; }
    }

    public class SubjectViewModel
    {
        public int SubjectId { get; set; }
        public string SubjectName { get; set; }
    }

    public class StudentInfoViewModel
    {
        // Used in GetStudentInfo JSON result
        // Lowercase to match JavaScript property names
        public bool success { get; set; }
        public string message { get; set; }
        public string StudentNumber { get; set; }
        public string FullName { get; set; }
        public string EnrollmentDate { get; set; }
        public string Gender { get; set; }
        public int? YearLevel { get; set; }
        public string Email { get; set; }
        public string ContactNumber { get; set; }
        public LedgerSummary Ledger { get; set; }
        public List<StudentFeeViewModel> Fees { get; set; }
        public List<CourseWithSubjects> Courses { get; set; }
        public List<StudentScholarshipViewModel> Scholarships { get; set; }
        public List<TransactionViewModel> Transactions { get; set; }
    }

    public class LedgerSummary
    {
        public decimal TotalCharge { get; set; }
        public decimal TotalPayment { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalRefund { get; set; }
        public decimal Balance { get; set; }
    }

    public class CourseWithSubjects
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; }
        public List<string> Subjects { get; set; }
    }
}