import { useCallback, useEffect, useRef, useState } from "react";
import api, { getAuthHeaders } from "../services/api";
import Navbar from "../components/Navbar";
import Swal from "sweetalert2";

const PAGE_SIZE = 10;

function ActivityLogs() {
  const [logs, setLogs] = useState([]);
  const [searchInput, setSearchInput] = useState("");
  const [searchTerm, setSearchTerm] = useState("");
  const [pageNumber, setPageNumber] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const isMountedRef = useRef(true);
  const latestLoadRequestId = useRef(0);

  const loadLogs = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;

    if (isMountedRef.current) {
      setLoading(true);
    }

    try {
      const response = await api.get("/activitylogs", {
        params: {
          pageNumber,
          pageSize: PAGE_SIZE,
          searchTerm,
        },
        headers: getAuthHeaders(),
      });

      if (!isMountedRef.current || requestId !== latestLoadRequestId.current) {
        return;
      }

      setLogs(response.data.logs || []);
      setTotalPages(Math.max(1, response.data.totalPages || 1));
    } catch (error) {
      console.error(error);
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        Swal.fire({
          icon: "error",
          title: "Activity Logs Error",
          text: "Failed to load activity logs.",
          confirmButtonColor: "#dc3545",
        });
      }
    } finally {
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        setLoading(false);
      }
    }
  }, [pageNumber, searchTerm]);

  useEffect(() => {
    isMountedRef.current = true;

    return () => {
      isMountedRef.current = false;
      latestLoadRequestId.current += 1;
    };
  }, []);

  useEffect(() => {
    loadLogs();
  }, [loadLogs]);

  // Debounce search input
  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setSearchTerm(searchInput);
      setPageNumber(1);
    }, 300);

    return () => window.clearTimeout(timeoutId);
  }, [searchInput]);

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Activity Logs</h2>
            <p className="page-subtitle">Review recorded actions across the system.</p>
          </div>
        </div>

        <div className="card">
          <div className="card-body">
            <div className="mb-3 reports-search">
              <input
                type="text"
                className="form-control"
                placeholder="Search Logs"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
              />
            </div>

            <div className="table-responsive">
              <table className="table table-striped table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th>Action</th>
                    <th>File Name</th>
                    <th>User</th>
                    <th>Timestamp</th>
                  </tr>
                </thead>

                <tbody>
                  {loading ? (
                    <tr>
                      <td colSpan="4" className="text-center py-4">
                        <span className="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                        Loading activity logs...
                      </td>
                    </tr>
                  ) : logs.length > 0 ? (
                    logs.map((log) => (
                      <tr key={log.id}>
                        <td>{log.action}</td>
                        <td>{log.fileName}</td>
                        <td>{log.userName || "System"}</td>
                        <td>
                          {new Date(
                            log.timestamp
                          ).toLocaleString()}
                        </td>
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td
                        colSpan="4"
                        className="text-center py-4"
                      >
                        <div className="empty-state">
                          <span className="empty-state-icon">
                            <i className="bi bi-clock-history" aria-hidden="true"></i>
                          </span>
                          <p className="empty-state-title">No activity logs</p>
                          <p className="empty-state-text">Matching audit activity will appear here.</p>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>

            <div className="d-flex justify-content-between align-items-center mt-3">
              <button
                className="btn btn-secondary"
                disabled={pageNumber === 1}
                onClick={() =>
                  setPageNumber(pageNumber - 1)
                }
              >
                <i className="bi bi-chevron-left" aria-hidden="true"></i>
                Previous
              </button>

              <span>
                Page {pageNumber} of {totalPages}
              </span>

              <button
                className="btn btn-secondary"
                disabled={pageNumber === totalPages}
                onClick={() =>
                  setPageNumber(pageNumber + 1)
                }
              >
                <i className="bi bi-chevron-right" aria-hidden="true"></i>
                Next
              </button>
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

export default ActivityLogs;
