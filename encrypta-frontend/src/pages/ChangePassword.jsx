import { useState } from "react";
import { useNavigate } from "react-router-dom";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

function ChangePassword() {
  const navigate = useNavigate();
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [visiblePasswords, setVisiblePasswords] = useState({
    current: false,
    next: false,
    confirm: false,
  });
  const [saving, setSaving] = useState(false);

  const submit = async (event) => {
    event.preventDefault();

    if (newPassword !== confirmPassword) {
      Swal.fire("Passwords Do Not Match", "Please confirm the new password.", "warning");
      return;
    }

    setSaving(true);

    try {
      await api.post(
        "/auth/change-password",
        { currentPassword, newPassword },
        { headers: getAuthHeaders() }
      );

      await Swal.fire("Password Changed", "Your password has been updated.", "success");
      navigate("/dashboard");
    } catch (error) {
      console.error(error);
      Swal.fire("Password Change Failed", getErrorMessage(error), "error");
    } finally {
      setSaving(false);
    }
  };

  const togglePasswordVisibility = (field) => {
    setVisiblePasswords((current) => ({
      ...current,
      [field]: !current[field],
    }));
  };

  return (
    <>
      <Navbar />
      <div className="container mt-4">
        <div className="card mx-auto" style={{ maxWidth: "560px" }}>
          <div className="card-body">
            <h2 className="page-title">Change Password</h2>
            <p className="page-subtitle mb-4">Update your account password.</p>
            <form onSubmit={submit}>
              <div className="mb-3">
                <label className="form-label">Current Password <span className="text-danger">*</span></label>
                <div className="input-group">
                  <input
                    type={visiblePasswords.current ? "text" : "password"}
                    className="form-control"
                    value={currentPassword}
                    onChange={(event) => setCurrentPassword(event.target.value)}
                    required
                  />
                  <PasswordToggleButton
                    visible={visiblePasswords.current}
                    onClick={() => togglePasswordVisibility("current")}
                  />
                </div>
              </div>
              <div className="mb-3">
                <label className="form-label">New Password <span className="text-danger">*</span></label>
                <div className="input-group">
                  <input
                    type={visiblePasswords.next ? "text" : "password"}
                    className="form-control"
                    value={newPassword}
                    onChange={(event) => setNewPassword(event.target.value)}
                    required
                  />
                  <PasswordToggleButton
                    visible={visiblePasswords.next}
                    onClick={() => togglePasswordVisibility("next")}
                  />
                </div>
              </div>
              <div className="mb-3">
                <label className="form-label">Confirm New Password <span className="text-danger">*</span></label>
                <div className="input-group">
                  <input
                    type={visiblePasswords.confirm ? "text" : "password"}
                    className="form-control"
                    value={confirmPassword}
                    onChange={(event) => setConfirmPassword(event.target.value)}
                    required
                  />
                  <PasswordToggleButton
                    visible={visiblePasswords.confirm}
                    onClick={() => togglePasswordVisibility("confirm")}
                  />
                </div>
              </div>
              <button className="btn btn-primary w-100" disabled={saving}>
                <i className="bi bi-check2-circle" aria-hidden="true"></i>
                {saving ? "Saving..." : "Change Password"}
              </button>
            </form>
          </div>
        </div>
      </div>
    </>
  );
}

function PasswordToggleButton({ visible, onClick }) {
  return (
    <button
      className="btn btn-outline-secondary"
      type="button"
      onClick={onClick}
      aria-label={visible ? "Hide password" : "Show password"}
      title={visible ? "Hide password" : "Show password"}
    >
      <i className={`bi ${visible ? "bi-eye-slash" : "bi-eye"}`} aria-hidden="true"></i>
    </button>
  );
}

function getErrorMessage(error) {
  const responseMessage = error.response?.data;
  return typeof responseMessage === "string"
    ? responseMessage
    : responseMessage?.message || "Unable to change password.";
}

export default ChangePassword;
