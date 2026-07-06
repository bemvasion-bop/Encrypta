import { useCallback, useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders, getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

function SecurityCenter() {
  const currentUser = getCurrentUser();
  const isAdministrator = currentUser?.role === "Administrator";
  const [summary, setSummary] = useState({});
  const [securityData, setSecurityData] = useState({
    lockedUsers: [],
    alerts: [],
    recentLogins: [],
    failedLogins: [],
    activeSessions: [],
    expiredShares: [],
    integrityViolations: [],
  });
  const [loading, setLoading] = useState(true);

  const loadSecurityCenter = useCallback(async () => {
    setLoading(true);

    try {
      const [summaryResponse, centerResponse] = await Promise.all([
        api.get("/security-center/summary", { headers: getAuthHeaders() }),
        api.get("/security-center", { headers: getAuthHeaders() }),
      ]);

      setSummary(summaryResponse.data || {});
      setSecurityData(centerResponse.data || {});
    } catch (error) {
      console.error(error);
      Swal.fire("Security Center Error", "Unable to load security data.", "error");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadSecurityCenter();
  }, [loadSecurityCenter]);

  const unlockUser = async (user) => {
    const result = await Swal.fire({
      title: "Unlock Account?",
      text: `${user.fullName} will be able to sign in again.`,
      icon: "question",
      showCancelButton: true,
      confirmButtonText: "Unlock",
      confirmButtonColor: "#0d6efd",
    });

    if (!result.isConfirmed) {
      return;
    }

    try {
      await api.post(
        `/security-center/unlock-user/${user.id}`,
        {},
        { headers: getAuthHeaders() }
      );

      Swal.fire("Account Unlocked", "The account has been unlocked.", "success");
      await loadSecurityCenter();
    } catch (error) {
      console.error(error);
      Swal.fire("Unlock Failed", "Unable to unlock this account.", "error");
    }
  };

  const resolveAlert = async (alert) => {
    try {
      await api.post(
        `/security-center/alerts/${alert.id}/resolve`,
        {},
        { headers: getAuthHeaders() }
      );

      Swal.fire("Alert Resolved", "The alert has been marked resolved.", "success");
      await loadSecurityCenter();
    } catch (error) {
      console.error(error);
      Swal.fire("Resolve Failed", "Unable to resolve this alert.", "error");
    }
  };

  const cards = [
    { label: "Failed Logins", value: summary.failedLogins || 0 },
    { label: "Locked Accounts", value: summary.lockedAccounts || 0 },
    { label: "Active Sessions", value: summary.activeSessions || 0 },
    { label: "Integrity Failures", value: summary.integrityFailures || 0 },
    { label: "Expired Shares", value: summary.expiredSharedFiles || 0 },
    { label: "Security Alerts", value: summary.securityAlerts || 0 },
  ];

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="d-flex flex-column flex-md-row justify-content-between gap-2 mb-3">
          <div>
            <h2 className="mb-1">Security Center</h2>
            <p className="text-muted mb-0">
              {isAdministrator ? "Enterprise controls and monitoring." : "Read-only security monitoring."}
            </p>
          </div>
          <button className="btn btn-outline-primary align-self-md-start" onClick={loadSecurityCenter}>
            Refresh
          </button>
        </div>

        <div className="row g-3 mb-4">
          {cards.map((card) => (
            <div className="col-12 col-sm-6 col-xl-2" key={card.label}>
              <div className="card shadow-sm h-100">
                <div className="card-body text-center">
                  <h6 className="text-muted mb-2">{card.label}</h6>
                  <h2 className="mb-0">{card.value}</h2>
                </div>
              </div>
            </div>
          ))}
        </div>

        {loading ? (
          <div className="alert alert-info">Loading security data...</div>
        ) : (
          <>
            <section className="mb-4">
              <h4>Locked Users</h4>
              <div className="table-responsive">
                <table className="table table-hover align-middle">
                  <thead className="table-light">
                    <tr>
                      <th>Name</th>
                      <th>Username</th>
                      <th>Role</th>
                      <th>Department</th>
                      <th>Failed Attempts</th>
                      <th>Locked Until</th>
                      {isAdministrator && <th>Actions</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {securityData.lockedUsers?.length ? (
                      securityData.lockedUsers.map((user) => (
                        <tr key={user.id}>
                          <td>{user.fullName}</td>
                          <td>{user.email}</td>
                          <td>{user.role}</td>
                          <td>{user.department}</td>
                          <td>{user.failedLoginAttempts}</td>
                          <td>{new Date(user.lockoutEnd).toLocaleString()}</td>
                          {isAdministrator && (
                            <td>
                              <button className="btn btn-primary btn-sm" onClick={() => unlockUser(user)}>
                                Unlock
                              </button>
                            </td>
                          )}
                        </tr>
                      ))
                    ) : (
                      <tr>
                        <td colSpan={isAdministrator ? "7" : "6"} className="text-center py-3">
                          No locked users.
                        </td>
                      </tr>
                    )}
                  </tbody>
                </table>
              </div>
            </section>

            <section className="mb-4">
              <h4>Security Alerts</h4>
              <div className="table-responsive">
                <table className="table table-hover align-middle">
                  <thead className="table-light">
                    <tr>
                      <th>Type</th>
                      <th>Message</th>
                      <th>Severity</th>
                      <th>User</th>
                      <th>IP Address</th>
                      <th>Created</th>
                      <th>Status</th>
                      {isAdministrator && <th>Actions</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {securityData.alerts?.length ? (
                      securityData.alerts.map((alert) => (
                        <tr key={alert.id}>
                          <td>{alert.alertType}</td>
                          <td>{alert.message}</td>
                          <td>{alert.severity}</td>
                          <td>{alert.userName || "System"}</td>
                          <td>{alert.ipAddress || "Unknown"}</td>
                          <td>{new Date(alert.createdAt).toLocaleString()}</td>
                          <td>
                            {alert.isResolved ? (
                              <span className="status-text status-success">Resolved</span>
                            ) : (
                              <span className="status-text status-warning">Open</span>
                            )}
                          </td>
                          {isAdministrator && (
                            <td>
                              <button
                                className="btn btn-outline-success btn-sm"
                                disabled={alert.isResolved}
                                onClick={() => resolveAlert(alert)}
                              >
                                Resolve
                              </button>
                            </td>
                          )}
                        </tr>
                      ))
                    ) : (
                      <tr>
                        <td colSpan={isAdministrator ? "8" : "7"} className="text-center py-3">
                          No alerts found.
                        </td>
                      </tr>
                    )}
                  </tbody>
                </table>
              </div>
            </section>

            <div className="row g-4">
              <SecurityList title="Recent Logins" items={securityData.recentLogins} fields={["user", "ipAddress", "device", "loginTime"]} />
              <SecurityList title="Failed Logins" items={securityData.failedLogins} fields={["userName", "fileName", "timestamp"]} />
              <SecurityList title="Active Sessions" items={securityData.activeSessions} fields={["user", "ipAddress", "device", "lastActivity"]} />
              <SecurityList title="Expired Shares" items={securityData.expiredShares} fields={["fileName", "owner", "recipient", "expirationDate"]} />
              <SecurityList title="Integrity Violations" items={securityData.integrityViolations} fields={["fileName", "integrityFailureCount"]} />
            </div>
          </>
        )}
      </div>
    </>
  );
}

function SecurityList({ title, items = [], fields }) {
  return (
    <div className="col-12 col-xl-6">
      <div className="card shadow-sm h-100">
        <div className="card-body">
          <h5 className="mb-3">{title}</h5>
          {items.length ? (
            <div className="table-responsive">
              <table className="table table-sm align-middle mb-0">
                <thead>
                  <tr>
                    {fields.map((field) => (
                      <th key={field}>{formatLabel(field)}</th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {items.map((item, index) => (
                    <tr key={`${title}-${index}`}>
                      {fields.map((field) => (
                        <td key={field}>{formatValue(field, item[field])}</td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <p className="text-muted mb-0">No records found.</p>
          )}
        </div>
      </div>
    </div>
  );
}

function formatLabel(value) {
  return value.replace(/([A-Z])/g, " $1").replace(/^./, (text) => text.toUpperCase());
}

function formatValue(field, value) {
  if (!value) {
    return "None";
  }

  if (field.toLowerCase().includes("time") || field.toLowerCase().includes("date")) {
    return new Date(value).toLocaleString();
  }

  return value;
}

export default SecurityCenter;
