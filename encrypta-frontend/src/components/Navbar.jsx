import { NavLink, useNavigate } from "react-router-dom";
import Swal from "sweetalert2";
import api, { getAuthHeaders, getCurrentUser } from "../services/api";

function Navbar() {
  const navigate = useNavigate();
  const currentUser = getCurrentUser();
  const role = currentUser?.role || "";

  const linksByRole = {
    Administrator: [
      { to: "/dashboard", label: "Dashboard", icon: "bi-speedometer2" },
      { to: "/users", label: "User Management", icon: "bi-people" },
      { to: "/admin-files", label: "File Oversight", icon: "bi-folder-check" },
      { to: "/departments", label: "Departments", icon: "bi-building" },
      { to: "/reports", label: "Reports", icon: "bi-bar-chart" },
      { to: "/logs", label: "Activity Logs", icon: "bi-clock-history" },
      { to: "/settings", label: "Settings", icon: "bi-gear" },
    ],
    Employee: [
      { to: "/dashboard", label: "Dashboard", icon: "bi-speedometer2" },
      { to: "/files", label: "My Files", icon: "bi-folder2-open" },
      { to: "/shared-with-me", label: "Shared With Me", icon: "bi-inbox" },
      { to: "/shared-by-me", label: "Shared By Me", icon: "bi-send" },
      { to: "/recycle-bin", label: "Recycle Bin", icon: "bi-archive" },
      { to: "/logs", label: "Activity Logs", icon: "bi-clock-history" },
      { to: "/settings", label: "Settings", icon: "bi-gear" },
    ],
    Auditor: [
      { to: "/dashboard", label: "Dashboard", icon: "bi-speedometer2" },
      { to: "/admin-files", label: "File Oversight", icon: "bi-folder-check" },
      { to: "/reports", label: "Reports", icon: "bi-bar-chart" },
      { to: "/logs", label: "Activity Logs", icon: "bi-clock-history" },
      { to: "/settings", label: "Settings", icon: "bi-gear" },
    ],
  };

  const navLinks = linksByRole[role] || [];

  const handleLogout = async () => {
    const result = await Swal.fire({
      title: "Logout?",
      text: "Do you want to end your session?",
      icon: "question",
      showCancelButton: true,
      confirmButtonText: "Logout",
      confirmButtonColor: "#dc3545",
    });

    if (result.isConfirmed) {
      try {
        await api.post("/auth/logout", {}, { headers: getAuthHeaders() });
      } catch (error) {
        console.error(error);
      }

      localStorage.removeItem("token");
      navigate("/");
    }
  };

  return (
    <aside className="encrypta-sidebar">
      <div className="encrypta-sidebar-header">
        <span className="encrypta-sidebar-brand">
          <span className="encrypta-brand-mark">
            <i className="bi bi-shield-lock" aria-hidden="true"></i>
          </span>
          Encrypta
        </span>
        {currentUser?.fullName && (
          <span className="encrypta-sidebar-user">{currentUser.fullName}</span>
        )}
        {role && <span className="encrypta-sidebar-role">{role}</span>}
      </div>

      <nav className="encrypta-sidebar-nav" aria-label="Main navigation">
        {navLinks.map((link) => (
          <NavLink
            key={link.to}
            className={({ isActive }) =>
              `encrypta-nav-link ${isActive ? "active" : ""}`
            }
            to={link.to}
          >
            <i className={`encrypta-nav-icon bi ${link.icon}`} aria-hidden="true"></i>
            {link.label}
          </NavLink>
        ))}
      </nav>

      <div className="encrypta-sidebar-footer">
        <button className="btn btn-danger w-100" onClick={handleLogout}>
          <i className="bi bi-box-arrow-right" aria-hidden="true"></i>
          Logout
        </button>
      </div>
    </aside>
  );
}

export default Navbar;
