import { useEffect, useState } from "react";
import api, { getAuthHeaders } from "../services/api";
import { Link, useNavigate } from "react-router-dom";
import Swal from "sweetalert2";


function Register() {
  const navigate = useNavigate();
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [roles, setRoles] = useState([]);
  const [departments, setDepartments] = useState([]);
  const [roleId, setRoleId] = useState("");
  const [departmentId, setDepartmentId] = useState("");

  useEffect(() => {
    const loadOptions = async () => {
      try {
        const token = localStorage.getItem("token");
        const response = await api.get("/auth/registration-options", {
          headers: token ? getAuthHeaders() : {},
        });

        setRoles(response.data.roles || []);
        setDepartments(response.data.departments || []);
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Registration Options Error",
          text: "Unable to load roles and departments.",
          confirmButtonColor: "#dc3545",
        });
      }
    };

    loadOptions();
  }, []);

  const validatePassword = (password) => {
    const regex =
      /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&]).{12,}$/;

    return regex.test(password);
  };

  const handleRegister = async (e) => {
    e.preventDefault();

    if (password !== confirmPassword) {
      Swal.fire({
        icon: "error",
        title: "Passwords Do Not Match",
        text: "Please make sure both password fields match.",
        confirmButtonColor: "#dc3545",
      });
      return;
    }

    if (!validatePassword(password)) {
      Swal.fire({
        icon: "warning",
        title: "Invalid Password",
        html: `
          Password must contain:
          <ul style="text-align:left;margin-top:10px;">
            <li>At least <b>12 characters</b></li>
            <li>One uppercase letter</li>
            <li>One lowercase letter</li>
            <li>One number</li>
            <li>One special character</li>
          </ul>
        `,
        confirmButtonText: "OK",
        confirmButtonColor: "#0d6efd",
      });
      return;
    }

    try {
      await api.post("/auth/register", {
        fullName,
        email,
        password,
        roleId: Number(roleId),
        departmentId: Number(departmentId),
      });

      const result = await Swal.fire({
        icon: "success",
        title: "Registration Successful",
        text: "Your account has been created successfully.",
        confirmButtonColor: "#198754",
      });

      if (result.isConfirmed) {
        navigate("/");
      }
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Registration Failed",
        text: "Unable to create your account.",
        confirmButtonColor: "#dc3545",
      });
    }
  };

  return (
    <div className="login-shell d-flex justify-content-center align-items-center p-3">
      <div className="card auth-card p-4">
        <div className="text-center mb-4">
          <div className="stat-icon mx-auto mb-3">
            <i className="bi bi-person-plus" aria-hidden="true"></i>
          </div>
          <h2 className="h3 mb-1">Create Account</h2>
          <p className="text-muted mb-0">Register for Encrypta access.</p>
        </div>

        <form onSubmit={handleRegister}>
          <div className="mb-3">
            <label className="form-label">Full Name <span className="text-danger">*</span></label>
            <input
              type="text"
              className="form-control"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              required
            />
          </div>

          <div className="mb-3">
            <label className="form-label">Email <span className="text-danger">*</span></label>
            <input
              type="email"
              className="form-control"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </div>

          <div className="mb-3">
            <label className="form-label">Password <span className="text-danger">*</span></label>
            <input
              type="password"
              className="form-control"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </div>

          <div className="mb-3">
            <label className="form-label">Role <span className="text-danger">*</span></label>
            <select
              className="form-select"
              value={roleId}
              onChange={(e) => setRoleId(e.target.value)}
              required
            >
              <option value="">Select role</option>
              {roles.map((role) => (
                <option key={role.id} value={role.id}>
                  {role.roleName}
                </option>
              ))}
            </select>
          </div>

          <div className="mb-3">
            <label className="form-label">Department <span className="text-danger">*</span></label>
            <select
              className="form-select"
              value={departmentId}
              onChange={(e) => setDepartmentId(e.target.value)}
              required
            >
              <option value="">Select department</option>
              {departments.map((department) => (
                <option key={department.id} value={department.id}>
                  {department.departmentName}
                </option>
              ))}
            </select>
          </div>

          <div className="mb-3">
            <label className="form-label">Confirm Password <span className="text-danger">*</span></label>
            <input
              type="password"
              className="form-control"
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
              required
            />
          </div>

          <button className="btn btn-primary w-100">
            <i className="bi bi-person-check" aria-hidden="true"></i>
            Register
          </button>


          <hr />

          <div className="text-center">
              <p className="mb-2">
                  Already have an account?
              </p>

              <Link
                  to="/"
                  className="btn btn-outline-secondary w-100"
              >
                  <i className="bi bi-arrow-left" aria-hidden="true"></i>
                  Back to Login
              </Link>
          </div>
        </form>
      </div>
    </div>
  );
}

export default Register;
