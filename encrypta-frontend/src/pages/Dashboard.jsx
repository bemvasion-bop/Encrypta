import { useEffect, useMemo, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders, getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

function Dashboard() {
  const currentUser = getCurrentUser();
  const role = currentUser?.role || "Employee";
  const [stats, setStats] = useState({});
  const [recentActivities, setRecentActivities] = useState([]);

  useEffect(() => {
    const loadDashboardData = async () => {
      try {
        const statsResponse = await api.get("/dashboard/stats", {
          headers: getAuthHeaders(),
        });

        setStats(statsResponse.data);
        setRecentActivities(statsResponse.data.recentActivities || []);
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Dashboard Error",
          text: "Failed to load dashboard data.",
          confirmButtonColor: "#dc3545",
        });
      }
    };

    loadDashboardData();
  }, []);

  const cards = useMemo(() => {
    if (role === "Administrator") {
      return [
        { label: "Total Users", value: stats.totalUsers || 0 },
        { label: "Total Departments", value: stats.totalDepartments || 0 },
        { label: "Total Files", value: stats.totalFiles || 0 },
        { label: "Encrypted Files", value: stats.encryptedFiles || 0 },
        { label: "Files Shared", value: stats.filesShared || 0 },
      ];
    }

    if (role === "Auditor") {
      return [
        { label: "Total Activities", value: stats.totalActivities || 0 },
        { label: "Files Reviewed", value: stats.filesReviewed || 0 },
        { label: "Security Events", value: stats.securityEvents || 0 },
      ];
    }

    return [
      { label: "My Files", value: stats.totalFiles || 0 },
      { label: "Encrypted Files", value: stats.encryptedFiles || 0 },
      { label: "Archived Files", value: stats.archivedFiles || 0 },
      { label: "Recent Activities", value: stats.totalLogs || 0 },
      { label: "Shared By Me", value: stats.filesSharedByMe || 0 },
      { label: "Shared With Me", value: stats.filesSharedWithMe || 0 },
    ];
  }, [role, stats]);

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Dashboard</h2>
            <p className="page-subtitle">
              {role}
              {currentUser?.department ? ` - ${currentUser.department}` : ""}
            </p>
          </div>

        </div>

        <div className="row g-3">
          {cards.map((card) => (
            <div className="col-12 col-md-4 col-xl-2" key={card.label}>
              <div className="card stat-card h-100">
                <div className="card-body">
                  <span className="stat-icon">
                    <i className="bi bi-activity" aria-hidden="true"></i>
                  </span>
                  <div>
                    <div className="stat-label">{card.label}</div>
                    <h2 className="stat-value">{card.value}</h2>
                  </div>
                </div>
              </div>
            </div>
          ))}
        </div>

        <div className="card mt-4">
          <div className="card-body">
            <h4 className="h5 mb-3">Recent Activity</h4>

            {recentActivities.length > 0 ? (
              <ul className="list-group">
                {recentActivities.map((activity, index) => (
                  <li
                    key={index}
                    className="list-group-item d-flex flex-column flex-md-row justify-content-between gap-2"
                  >
                    <span>
                      <strong>{activity.action}</strong> - {activity.fileName}
                    </span>

                    <span className="text-muted text-nowrap">
                      {new Date(activity.timestamp).toLocaleString()}
                    </span>
                  </li>
                ))}
              </ul>
            ) : (
              <div className="empty-state">
                <span className="empty-state-icon">
                  <i className="bi bi-clock-history" aria-hidden="true"></i>
                </span>
                <p className="empty-state-title">No recent activity</p>
                <p className="empty-state-text">Activity will appear here after users work with files.</p>
              </div>
            )}
          </div>
        </div>
      </div>
    </>
  );
}

export default Dashboard;
