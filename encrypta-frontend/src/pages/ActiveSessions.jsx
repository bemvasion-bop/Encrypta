import { useCallback, useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

function ActiveSessions() {
  const [sessions, setSessions] = useState([]);
  const [loading, setLoading] = useState(true);

  const loadSessions = useCallback(async () => {
    setLoading(true);

    try {
      const response = await api.get("/auth/sessions", {
        headers: getAuthHeaders(),
      });

      setSessions(response.data || []);
    } catch (error) {
      console.error(error);
      Swal.fire("Sessions Error", "Unable to load your sessions.", "error");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadSessions();
  }, [loadSessions]);

  const terminateSession = async (session) => {
    const result = await Swal.fire({
      title: "Terminate Session?",
      text: "This session will be signed out immediately.",
      icon: "warning",
      showCancelButton: true,
      confirmButtonText: "Terminate",
      confirmButtonColor: "#dc3545",
    });

    if (!result.isConfirmed) {
      return;
    }

    try {
      await api.post(
        `/auth/sessions/${session.id}/terminate`,
        {},
        { headers: getAuthHeaders() }
      );

      Swal.fire("Session Ended", "The session was terminated.", "success");
      await loadSessions();
    } catch (error) {
      console.error(error);
      Swal.fire("Terminate Failed", "Unable to terminate this session.", "error");
    }
  };

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="d-flex flex-column flex-md-row justify-content-between gap-2 mb-3">
          <div>
            <h2 className="mb-1">Active Sessions</h2>
            <p className="text-muted mb-0">Review and terminate account sessions.</p>
          </div>
          <button className="btn btn-outline-primary align-self-md-start" onClick={loadSessions}>
            Refresh
          </button>
        </div>

        <div className="card shadow-sm">
          <div className="card-body p-0">
            <div className="table-responsive">
              <table className="table table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th>Device</th>
                    <th>IP Address</th>
                    <th>Browser</th>
                    <th>Login Time</th>
                    <th>Last Activity</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {loading ? (
                    <tr>
                      <td colSpan="7" className="text-center py-4">
                        Loading sessions...
                      </td>
                    </tr>
                  ) : sessions.length > 0 ? (
                    sessions.map((session) => (
                      <tr key={session.id}>
                        <td>{session.device || "Unknown"}</td>
                        <td>{session.ipAddress || "Unknown"}</td>
                        <td className="session-browser-cell">{session.browser || "Unknown"}</td>
                        <td>{new Date(session.loginTime).toLocaleString()}</td>
                        <td>{new Date(session.lastActivity).toLocaleString()}</td>
                        <td>
                          {session.isActive ? (
                            <span className="status-text status-success">Active</span>
                          ) : (
                            <span className="status-text status-muted">Ended</span>
                          )}
                        </td>
                        <td>
                          <button
                            className="btn btn-danger btn-sm"
                            disabled={!session.isActive}
                            onClick={() => terminateSession(session)}
                          >
                            Terminate
                          </button>
                        </td>
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td colSpan="7" className="text-center py-4">
                        No sessions found.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

export default ActiveSessions;
