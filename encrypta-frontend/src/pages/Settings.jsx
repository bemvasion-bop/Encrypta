import { Link } from "react-router-dom";
import Navbar from "../components/Navbar";
import { getCurrentUser } from "../services/api";

function Settings() {
  const currentUser = getCurrentUser();
  const role = currentUser?.role || "";

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Settings</h2>
            <p className="page-subtitle">Manage your account and security preferences.</p>
          </div>
        </div>

        <div className="row g-3">
          <div className="col-12 col-xl-4">
            <div className="card h-100">
              <div className="card-body">
                <h5 className="mb-3">Profile</h5>
                <dl className="mb-0">
                  <dt>Name</dt>
                  <dd>{currentUser?.fullName || "Unknown"}</dd>
                  <dt>Email</dt>
                  <dd>{currentUser?.email || "Unknown"}</dd>
                  <dt>Role</dt>
                  <dd>{role || "Unknown"}</dd>
                  <dt>Department</dt>
                  <dd>{currentUser?.department || "Unknown"}</dd>
                </dl>
              </div>
            </div>
          </div>

          <div className="col-12 col-xl-8">
            <div className="row g-3">
              <SettingsAction
                title="Change Password"
                description="Update your account password."
                to="/change-password"
              />
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

function SettingsAction({ title, description, to }) {
  return (
    <div className="col-12 col-md-6">
      <div className="card h-100">
        <div className="card-body d-flex flex-column">
          <h5>{title}</h5>
          <p className="text-muted flex-grow-1">{description}</p>
          <Link className="btn btn-primary align-self-start" to={to}>
            <i className="bi bi-box-arrow-up-right" aria-hidden="true"></i>
            Open
          </Link>
        </div>
      </div>
    </div>
  );
}

export default Settings;
