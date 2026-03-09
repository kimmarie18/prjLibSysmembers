using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace prjLibrarySystem
{
    public partial class Members : System.Web.UI.Page
    {
        string connStr = ConfigurationManager.ConnectionStrings["LibrarySystemDB"].ConnectionString;

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                LoadMembers();
            }
        }

        private void LoadMembers(string search = "", string role = "", string status = "")
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                string query = @"
               SELECT 
                    m.MemberID,
                    u.UserID,
                    ISNULL(m.FullName, u.UserID) AS FullName,
                    u.Email,
                    m.YearLevel,
                    m.Course,
                    u.Role,
                    u.CreatedAt AS RegisterDate,
                    u.IsActive
                FROM tblUsers u
                LEFT JOIN tblMembers m ON m.UserID = u.UserID
                WHERE (@Search = '' OR 
                      ISNULL(m.FullName,'') LIKE @Search 
                      OR u.UserID LIKE @Search 
                      OR u.Email LIKE @Search)
                AND (@Role = '' OR u.Role = @Role)
                AND (@Status = '' OR 
                     (@Status = 'Active' AND u.IsActive = 1) OR
                     (@Status = 'Inactive' AND u.IsActive = 0))
                ORDER BY u.CreatedAt DESC";

                SqlCommand cmd = new SqlCommand(query, conn);
                cmd.Parameters.AddWithValue("@Search", search == "" ? "" : "%" + search + "%");
                cmd.Parameters.AddWithValue("@Role", role);
                cmd.Parameters.AddWithValue("@Status", status);

                SqlDataAdapter da = new SqlDataAdapter(cmd);
                DataTable dt = new DataTable();
                da.Fill(dt);

                gvMembers.DataSource = dt;
                gvMembers.DataBind();
            }
        }

        protected void btnSaveMember_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(hfEditingMemberId.Value))
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();

                    SqlCommand cmd = new SqlCommand(@"
                        UPDATE tblUsers
                        SET Email = @Email
                        WHERE UserID = @UserID", conn);

                    cmd.Parameters.AddWithValue("@UserID", hfEditingMemberId.Value);
                    cmd.Parameters.AddWithValue("@Email", txtEmail.Text);

                    cmd.ExecuteNonQuery();
                }

                hfEditingMemberId.Value = "";
                LoadMembers();
                return;
            }

            string role = hfSelectedRole.Value;
            if (string.IsNullOrEmpty(role))
                role = "Student";

            using (SqlConnection conn = new SqlConnection(connStr))
            {
                conn.Open();
                SqlTransaction trans = conn.BeginTransaction();

                try
                {
                    // Insert into tblUsers
                    SqlCommand cmdUser = new SqlCommand(@"
                        INSERT INTO tblUsers (UserID, PasswordHash, Role, Email, IsActive)
                        VALUES (@UserID, @Password, @Role, @Email, 1)", conn, trans);

                    cmdUser.Parameters.AddWithValue("@UserID", txtUserId.Text);
                    cmdUser.Parameters.AddWithValue("@Password", txtPassword.Text);
                    cmdUser.Parameters.AddWithValue("@Role", role);
                    cmdUser.Parameters.AddWithValue("@Email", txtEmail.Text);
                    cmdUser.ExecuteNonQuery();

                    // Insert into tblMembers ONLY if Student
                    if (role == "Student")
                    {
                        SqlCommand cmdMember = new SqlCommand(@"
                            INSERT INTO tblMembers (UserID, FullName, Course, YearLevel)
                            VALUES (@UserID, @FullName, @Course, @YearLevel)", conn, trans);

                        cmdMember.Parameters.AddWithValue("@UserID", txtUserId.Text);
                        cmdMember.Parameters.AddWithValue("@FullName", txtFullName.Text);
                        cmdMember.Parameters.AddWithValue("@Course", ddlCourse.SelectedValue);
                        cmdMember.Parameters.AddWithValue("@YearLevel", ddlYearLevel.SelectedIndex + 1);

                        cmdMember.ExecuteNonQuery();
                    }

                    trans.Commit();
                }
                catch
                {
                    trans.Rollback();
                    throw;
                }
            }

            LoadMembers();
        }

        protected void gvMembers_RowCommand(object sender, System.Web.UI.WebControls.GridViewCommandEventArgs e)
        {
            string userId = e.CommandArgument.ToString();

            if (e.CommandName == "DeleteMember")
            {
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        SqlCommand cmd = new SqlCommand(@"
                            DELETE FROM tblUsers
                            WHERE UserID = @UserID", conn);

                        cmd.Parameters.AddWithValue("@UserID", userId);
                        cmd.ExecuteNonQuery();
                    }
                    LoadMembers();
                }
                catch (Exception ex)
                {
                    ClientScript.RegisterStartupScript(this.GetType(),
                        "ErrorDelete", $"alert('Error deleting member: {ex.Message}');", true);
                }
            }

            if (e.CommandName == "ToggleStatus")
            {
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        SqlCommand cmd = new SqlCommand(@"
                            UPDATE tblUsers
                            SET IsActive = CASE WHEN IsActive = 1 THEN 0 ELSE 1 END
                            WHERE UserID = @UserID", conn);

                        cmd.Parameters.AddWithValue("@UserID", userId);
                        cmd.ExecuteNonQuery();
                    }
                    LoadMembers();
                }
                catch (Exception ex)
                {
                    ClientScript.RegisterStartupScript(this.GetType(),
                        "ErrorToggle", $"alert('Error toggling status: {ex.Message}');", true);
                }
            }

            if (e.CommandName == "EditMember")
            {
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();

                        SqlCommand cmd = new SqlCommand(@"
                            SELECT u.UserID, u.Email, u.Role,
                                   m.FullName, m.Course, m.YearLevel
                            FROM tblUsers u
                            LEFT JOIN tblMembers m ON u.UserID = m.UserID
                            WHERE u.UserID = @UserID", conn);

                        cmd.Parameters.AddWithValue("@UserID", userId);

                        SqlDataReader dr = cmd.ExecuteReader();

                        if (dr.Read())
                        {
                            // Fill the form fields
                            txtUserId.Text = dr["UserID"].ToString();
                            txtEmail.Text = dr["Email"].ToString();
                            txtFullName.Text = dr["FullName"].ToString();

                            string role = dr["Role"].ToString();
                            hfSelectedRole.Value = role;

                            lblRegisterTitle.Text = "Edit " + role + " Member";
                            lblRoleText.Text = "Member Role";   

                            if (role == "Student")
                            {
                                ddlCourse.SelectedValue = dr["Course"].ToString();
                                if (dr["YearLevel"] != DBNull.Value)
                                    ddlYearLevel.SelectedIndex = Convert.ToInt32(dr["YearLevel"]) - 1;

                                btnAdminRole.Visible = false;
                                btnStudentRole.Visible = true;
                            }
                            else
                            {
                                ddlCourse.SelectedIndex = 0;
                                ddlYearLevel.SelectedIndex = 0;

                                btnStudentRole.Visible = false;
                                btnAdminRole.Visible = true;
                            }

                            hfEditingMemberId.Value = userId;


                            // Prevent editing UserID
                            txtUserId.Enabled = false;
                        }

                        dr.Close();
                    }

                    ScriptManager.RegisterStartupScript(this, this.GetType(),
                        "OpenModal", "var myModal = new bootstrap.Modal(document.getElementById('memberModal')); myModal.show();", true);
                }
                catch (Exception ex)
                {
                    ClientScript.RegisterStartupScript(this.GetType(),
                        "ErrorEdit", $"alert('Error loading member data: {ex.Message}');", true);
                }
            }

        }

        protected void btnSearchMember_Click(object sender, EventArgs e)
        {
            LoadMembers(txtSearchMember.Text,
                        ddlMembershipType.SelectedValue,
                        ddlStatus.SelectedValue);
        }

        protected void ddlMembershipType_SelectedIndexChanged(object sender, EventArgs e)
        {
            Response.Write("Role filter: " + ddlMembershipType.SelectedValue);

            LoadMembers(txtSearchMember.Text,
                        ddlMembershipType.SelectedValue,
                        ddlStatus.SelectedValue);
        }

        protected void ddlStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadMembers(txtSearchMember.Text,
                        ddlMembershipType.SelectedValue,
                        ddlStatus.SelectedValue);
        }

        protected void gvMembers_PageIndexChanging(object sender, System.Web.UI.WebControls.GridViewPageEventArgs e)
        {
            gvMembers.PageIndex = e.NewPageIndex;

            LoadMembers(
                txtSearchMember.Text,
                ddlMembershipType.SelectedValue,
                ddlStatus.SelectedValue
            );
        }

        protected void btnAddNewMember_Click(object sender, EventArgs e)
        {
            hfEditingMemberId.Value = "";

            txtUserId.Enabled = true;
            txtUserId.Text = "";
            txtFullName.Text = "";
            txtEmail.Text = "";
            txtPassword.Text = "";

            ddlCourse.SelectedIndex = 0;
            ddlYearLevel.SelectedIndex = 0;

            hfSelectedRole.Value = "Student";

            // SHOW BOTH ROLE BUTTONS
            btnStudentRole.Visible = true;
            btnAdminRole.Visible = true;

            lblRegisterTitle.Text = "Add Student Member";
            lblRoleText.Text = "Select Member Role";


            ScriptManager.RegisterStartupScript(this, this.GetType(),
                "OpenModal",
                "var myModal = new bootstrap.Modal(document.getElementById('memberModal')); myModal.show();",
                true);
        }
    }
}