import { useState } from "react";
import api from "../services/api";
import Swal from "sweetalert2";

function Login() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleLogin = async (event) => {
    event.preventDefault();
    setIsSubmitting(true);

    try {
      const response = await api.post("/auth/login", { email, password });

      localStorage.setItem("token", response.data.token);

      if (response.data.passwordExpiresSoon) {
        await Swal.fire({
          icon: "warning",
          title: "Password Expiring Soon",
          text: "Your password expires within 7 days. Please change it soon.",
          confirmButtonColor: "#ffc107",
        });
      }

      window.location.href = "/dashboard";
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Login Failed",
        text: getErrorMessage(error, "Invalid username or password."),
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <div className="login-shell d-flex justify-content-center align-items-center p-3">
      <div className="card auth-card p-4">
        <div className="text-center mb-4">
          <div className="stat-icon mx-auto mb-3">
            <i className="bi bi-shield-lock" aria-hidden="true"></i>
          </div>
          <h1 className="fw-bold h2">Encrypta</h1>
          <p className="text-muted mb-0">Secure File Management Platform</p>
        </div>

        <form onSubmit={handleLogin}>
          <div className="mb-3">
            <label className="form-label fw-semibold">Username <span className="text-danger">*</span></label>
            <input
              type="text"
              className="form-control"
              placeholder="Enter your username"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </div>

          <div className="mb-4">
            <label className="form-label fw-semibold">Password <span className="text-danger">*</span></label>
            <div className="input-group">
              <input
                type={showPassword ? "text" : "password"}
                className="form-control"
                placeholder="Enter your password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                required
              />
              <button
                className="btn btn-outline-secondary"
                type="button"
                onClick={() => setShowPassword((current) => !current)}
                aria-label={showPassword ? "Hide password" : "Show password"}
                title={showPassword ? "Hide password" : "Show password"}
              >
                <i className={`bi ${showPassword ? "bi-eye-slash" : "bi-eye"}`} aria-hidden="true"></i>
              </button>
            </div>
          </div>

          <button type="submit" className="btn btn-primary w-100 mb-3" disabled={isSubmitting}>
            <i className="bi bi-box-arrow-in-right" aria-hidden="true"></i>
            {isSubmitting ? "Logging in..." : "Login"}
          </button>
        </form>
      </div>
    </div>
  );
}

function getErrorMessage(error, fallbackMessage) {
  const responseMessage = error.response?.data;

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return (
    responseMessage?.message ||
    responseMessage?.Message ||
    responseMessage?.detail ||
    responseMessage?.title ||
    fallbackMessage
  );
}

export default Login;
