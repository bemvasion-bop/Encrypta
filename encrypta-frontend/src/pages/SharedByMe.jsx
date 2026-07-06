import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

const DEFAULT_PAGE_NUMBER = 1;
const PAGE_SIZE = 10;

const SORT_OPTIONS = {
  newest: "Newest",
  oldest: "Oldest",
  nameAz: "NameAZ",
  nameZa: "NameZA",
};

const getErrorMessage = (error, fallbackMessage) => {
  const responseMessage = error.response?.data;

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return responseMessage?.message || responseMessage?.Message || fallbackMessage;
};

const getPermissionBadgeClass = (permission) => {
  if (permission === "Editor") {
    return "bg-success";
  }

  if (permission === "Downloader") {
    return "bg-primary";
  }

  return "bg-secondary";
};

function SharedByMe() {
  const [shares, setShares] = useState([]);
  const [searchTerm, setSearchTerm] = useState("");
  const [sortBy, setSortBy] = useState(SORT_OPTIONS.newest);
  const [pageNumber, setPageNumber] = useState(DEFAULT_PAGE_NUMBER);
  const [selectedShare, setSelectedShare] = useState(null);
  const [permission, setPermission] = useState("Viewer");
  const [isUpdatingPermission, setIsUpdatingPermission] = useState(false);
  const [paginationMeta, setPaginationMeta] = useState({
    totalShares: 0,
    totalPages: 1,
  });

  const latestLoadRequestId = useRef(0);
  const closePermissionModalButtonRef = useRef(null);

  const queryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      sortBy,
    }),
    [pageNumber, searchTerm, sortBy]
  );

  const loadShares = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;

    try {
      const response = await api.get("/files/shared-by-me", {
        params: queryParams,
        headers: getAuthHeaders(),
      });

      if (requestId !== latestLoadRequestId.current) {
        return response.data;
      }

      setShares(response.data.shares || []);
      setPaginationMeta({
        totalShares: response.data.totalShares || 0,
        totalPages: Math.max(1, response.data.totalPages || 1),
      });

      return response.data;
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Shared Files Error",
        text: "Failed to load files you shared.",
        confirmButtonColor: "#dc3545",
      });
      throw error;
    }
  }, [queryParams]);

  useEffect(() => {
    loadShares().catch(() => {});
  }, [loadShares]);

  const refreshAfterMutation = useCallback(async () => {
    const data = await loadShares();

    if (
      pageNumber > DEFAULT_PAGE_NUMBER &&
      data.shares?.length === 0 &&
      data.totalShares > 0
    ) {
      setPageNumber((currentPageNumber) =>
        Math.max(DEFAULT_PAGE_NUMBER, currentPageNumber - 1)
      );
    }
  }, [loadShares, pageNumber]);

  const openPermissionModal = useCallback((share) => {
    setSelectedShare(share);
    setPermission(share.permission);
  }, []);

  const updatePermission = useCallback(async () => {
    if (!selectedShare || isUpdatingPermission) {
      return;
    }

    setIsUpdatingPermission(true);

    try {
      await api.post(
        `/files/update-permission/${selectedShare.id}`,
        {
          permission,
        },
        {
          headers: getAuthHeaders(),
        }
      );

      Swal.fire({
        icon: "success",
        title: "Permission Updated",
        text: "The share permission has been updated.",
        timer: 1500,
        showConfirmButton: false,
      });

      closePermissionModalButtonRef.current?.click();
      setSelectedShare(null);
      await refreshAfterMutation();
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Update Failed",
        text: getErrorMessage(error, "Failed to update permission."),
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsUpdatingPermission(false);
    }
  }, [isUpdatingPermission, permission, refreshAfterMutation, selectedShare]);

  const revokeShare = useCallback(
    async (share) => {
      const result = await Swal.fire({
        title: "Revoke Access?",
        text: "The recipient will no longer be able to access this file.",
        icon: "warning",
        showCancelButton: true,
        confirmButtonText: "Revoke",
        confirmButtonColor: "#dc3545",
      });

      if (!result.isConfirmed) {
        return;
      }

      try {
        await api.post(
          `/files/revoke/${share.id}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "Access Revoked",
          text: "The share has been revoked.",
          timer: 1500,
          showConfirmButton: false,
        });

        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Revoke Failed",
          text: getErrorMessage(error, "Failed to revoke access."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const extendShare = useCallback(
    async (share) => {
      const result = await Swal.fire({
        title: "Extend Share",
        input: "date",
        inputLabel: "New expiration date",
        inputValue: share.expirationDate
          ? new Date(share.expirationDate).toISOString().slice(0, 10)
          : "",
        showCancelButton: true,
        confirmButtonText: "Extend",
        confirmButtonColor: "#0d6efd",
        inputValidator: (value) => (!value ? "Choose an expiration date." : undefined),
      });

      if (!result.isConfirmed) {
        return;
      }

      try {
        await api.post(
          `/files/extend/${share.id}`,
          { expirationDate: result.value },
          { headers: getAuthHeaders() }
        );

        Swal.fire({
          icon: "success",
          title: "Share Extended",
          text: "The share expiration has been updated.",
          timer: 1500,
          showConfirmButton: false,
        });

        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Extend Failed",
          text: getErrorMessage(error, "Failed to extend share."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const removeShare = useCallback(
    async (share) => {
      const result = await Swal.fire({
        title: "Remove Share?",
        text: "The sharing record will be permanently removed.",
        icon: "warning",
        showCancelButton: true,
        confirmButtonText: "Remove",
        confirmButtonColor: "#dc3545",
      });

      if (!result.isConfirmed) {
        return;
      }

      try {
        await api.delete(`/files/remove-share/${share.id}`, {
          headers: getAuthHeaders(),
        });

        Swal.fire({
          icon: "success",
          title: "Share Removed",
          text: "The share was removed.",
          timer: 1500,
          showConfirmButton: false,
        });

        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Remove Failed",
          text: getErrorMessage(error, "Failed to remove share."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const handleSearchChange = useCallback((event) => {
    setSearchTerm(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const handleSortChange = useCallback((event) => {
    setSortBy(event.target.value);
    setPageNumber(DEFAULT_PAGE_NUMBER);
  }, []);

  const goToPreviousPage = useCallback(() => {
    setPageNumber((currentPageNumber) =>
      Math.max(DEFAULT_PAGE_NUMBER, currentPageNumber - 1)
    );
  }, []);

  const goToNextPage = useCallback(() => {
    setPageNumber((currentPageNumber) =>
      Math.min(paginationMeta.totalPages, currentPageNumber + 1)
    );
  }, [paginationMeta.totalPages]);

  const goToPage = useCallback((nextPageNumber) => {
    setPageNumber(nextPageNumber);
  }, []);

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Shared By Me</h2>
            <p className="page-subtitle">Review and manage access you granted to other users.</p>
          </div>
        </div>

        <div className="row g-2 toolbar">
          <div className="col-12 col-lg-8">
            <input
              type="text"
              className="form-control"
              placeholder="Search file, recipient, or department..."
              value={searchTerm}
              onChange={handleSearchChange}
            />
          </div>

          <div className="col-12 col-lg-4">
            <select
              className="form-select"
              value={sortBy}
              onChange={handleSortChange}
            >
              <option value={SORT_OPTIONS.newest}>Newest</option>
              <option value={SORT_OPTIONS.oldest}>Oldest</option>
              <option value={SORT_OPTIONS.nameAz}>Name (A-Z)</option>
              <option value={SORT_OPTIONS.nameZa}>Name (Z-A)</option>
            </select>
          </div>
        </div>

        <div className="card">
          <div className="card-body p-0">
            <div className="table-responsive">
              <table className="table table-striped table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th>File Name</th>
                    <th>Recipient</th>
                    <th>Department</th>
                    <th>Permission</th>
                    <th>Expiration</th>
                    <th>Downloads</th>
                    <th>Watermark</th>
                    <th>Status</th>
                    <th>Shared Date</th>
                    <th className="sharing-actions-column">Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {shares.length > 0 ? (
                    shares.map((share) => (
                      <tr key={share.id}>
                        <td>{share.fileName}</td>
                        <td>{share.recipient}</td>
                        <td>{share.department}</td>
                        <td>
                          <span className={`badge ${getPermissionBadgeClass(share.permission)}`}>
                            {share.permission}
                          </span>
                        </td>
                        <td>
                          {share.expirationDate
                            ? new Date(share.expirationDate).toLocaleDateString()
                            : "None"}
                        </td>
                        <td>
                          {share.maxDownloads
                            ? `${share.downloadCount} / ${share.maxDownloads}`
                            : `${share.downloadCount} / Unlimited`}
                        </td>
                        <td>{share.watermark ? "Enabled" : "Disabled"}</td>
                        <td>
                          {share.isRevoked ? (
                            <span className="status-text status-dark">Revoked</span>
                          ) : share.isExpired ? (
                            <span className="status-text status-danger">Expired</span>
                          ) : (
                            <span className="status-text status-success">Active</span>
                          )}
                        </td>
                        <td>{new Date(share.sharedDate).toLocaleString()}</td>
                        <td>
                          <div className="table-actions">
                            <button
                              className="btn btn-outline-primary btn-sm text-nowrap sharing-action-button"
                              data-bs-toggle="modal"
                              data-bs-target="#permissionModal"
                              onClick={() => openPermissionModal(share)}
                              disabled={share.isRevoked}
                            >
                              <i className="bi bi-pencil-square" aria-hidden="true"></i>
                              Change Permission
                            </button>

                            <button
                              className="btn btn-danger btn-sm text-nowrap sharing-action-button"
                              onClick={() => revokeShare(share)}
                              disabled={share.isRevoked}
                            >
                              <i className="bi bi-slash-circle" aria-hidden="true"></i>
                              Revoke Access
                            </button>

                            <button
                              className="btn btn-outline-primary btn-sm text-nowrap sharing-action-button"
                              onClick={() => extendShare(share)}
                            >
                              <i className="bi bi-calendar-plus" aria-hidden="true"></i>
                              Extend
                            </button>

                            <button
                              className="btn btn-outline-danger btn-sm text-nowrap sharing-action-button"
                              onClick={() => removeShare(share)}
                            >
                              <i className="bi bi-trash" aria-hidden="true"></i>
                              Remove
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td colSpan="10" className="text-center py-4">
                        <div className="empty-state">
                          <span className="empty-state-icon">
                            <i className="bi bi-send" aria-hidden="true"></i>
                          </span>
                          <p className="empty-state-title">No outgoing shares</p>
                          <p className="empty-state-text">Files you share with others will appear here.</p>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <nav className="mt-3" aria-label="Shared by me pagination">
          <ul className="pagination justify-content-center">
            <li className={`page-item ${pageNumber === 1 ? "disabled" : ""}`}>
              <button className="page-link" onClick={goToPreviousPage}>
                Previous
              </button>
            </li>

            {Array.from({ length: paginationMeta.totalPages }, (_, index) => {
              const paginationPageNumber = index + 1;

              return (
                <li
                  key={paginationPageNumber}
                  className={`page-item ${
                    pageNumber === paginationPageNumber ? "active" : ""
                  }`}
                >
                  <button
                    className="page-link"
                    onClick={() => goToPage(paginationPageNumber)}
                  >
                    {paginationPageNumber}
                  </button>
                </li>
              );
            })}

            <li
              className={`page-item ${
                pageNumber === paginationMeta.totalPages ? "disabled" : ""
              }`}
            >
              <button className="page-link" onClick={goToNextPage}>
                Next
              </button>
            </li>
          </ul>
        </nav>

        <div
          className="modal fade"
          id="permissionModal"
          tabIndex="-1"
          aria-hidden="true"
        >
          <div className="modal-dialog">
            <div className="modal-content">
              <div className="modal-header">
                <h5 className="modal-title">Change Permission</h5>
                <button
                  ref={closePermissionModalButtonRef}
                  type="button"
                  className="btn-close"
                  data-bs-dismiss="modal"
                  aria-label="Close permission modal"
                ></button>
              </div>

              <div className="modal-body">
                <select
                  className="form-select"
                  value={permission}
                  onChange={(event) => setPermission(event.target.value)}
                >
                  <option value="Viewer">Viewer</option>
                  <option value="Downloader">Downloader</option>
                  <option value="Editor">Editor</option>
                </select>
              </div>

              <div className="modal-footer">
                <button
                  type="button"
                  className="btn btn-secondary"
                  data-bs-dismiss="modal"
                >
                  <i className="bi bi-x-lg" aria-hidden="true"></i>
                  Cancel
                </button>

                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={updatePermission}
                  disabled={isUpdatingPermission}
                >
                  <i className="bi bi-check2" aria-hidden="true"></i>
                  {isUpdatingPermission ? "Saving..." : "Save"}
                </button>
              </div>
            </div>
          </div>
        </div>
      </div>
    </>
  );
}

export default SharedByMe;
