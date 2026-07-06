import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getCurrentUser } from "../services/api";
import Swal from "sweetalert2";

const DEFAULT_PAGE_NUMBER = 1;
const PAGE_SIZE = 10;

const SORT_OPTIONS = {
  newest: "Newest",
  oldest: "Oldest",
  nameAz: "NameAZ",
  nameZa: "NameZA",
};

const getAuthHeaders = () => ({
  Authorization: `Bearer ${localStorage.getItem("token")}`,
});

const getErrorMessage = (error, fallbackMessage) => {
  const responseMessage = error.response?.data;

  if (typeof responseMessage === "string") {
    return responseMessage;
  }

  return responseMessage?.message || responseMessage?.Message || fallbackMessage;
};

function RecycleBin() {
  const canModifyFiles = getCurrentUser()?.role === "Employee";
  const [files, setFiles] = useState([]);
  const [searchTerm, setSearchTerm] = useState("");
  const [sortBy, setSortBy] = useState(SORT_OPTIONS.newest);
  const [isDeleting, setIsDeleting] = useState(false);
  const [pageNumber, setPageNumber] = useState(DEFAULT_PAGE_NUMBER);
  const [paginationMeta, setPaginationMeta] = useState({
    totalFiles: 0,
    totalPages: 1,
  });

  const latestLoadRequestId = useRef(0);

  const fileQueryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      sortBy,
    }),
    [pageNumber, searchTerm, sortBy]
  );

  const loadFiles = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;

    try {
      const response = await api.get("/files/recycle-bin", {
        params: fileQueryParams,
        headers: getAuthHeaders(),
      });

      if (requestId !== latestLoadRequestId.current) {
        return response.data;
      }

      setFiles(response.data.files || []);
      setPaginationMeta({
        totalFiles: response.data.totalFiles || 0,
        totalPages: Math.max(1, response.data.totalPages || 1),
      });

      return response.data;
    } catch (error) {
      console.error(error);

      if (requestId === latestLoadRequestId.current) {
        Swal.fire({
          icon: "error",
          title: "Recycle Bin Error",
          text: "Failed to load archived files.",
          confirmButtonColor: "#dc3545",
        });
      }

      throw error;
    }
  }, [fileQueryParams]);

  useEffect(() => {
    loadFiles().catch(() => {});
  }, [loadFiles]);

  const refreshAfterMutation = useCallback(async () => {
    const data = await loadFiles();

    if (
      pageNumber > DEFAULT_PAGE_NUMBER &&
      data.files?.length === 0 &&
      data.totalFiles > 0
    ) {
      setPageNumber((currentPageNumber) =>
        Math.max(DEFAULT_PAGE_NUMBER, currentPageNumber - 1)
      );
    }
  }, [loadFiles, pageNumber]);

  const restoreFile = useCallback(
    async (id) => {
      const result = await Swal.fire({
        title: "Restore File?",
        text: "The file will be restored to My Files.",
        icon: "question",
        showCancelButton: true,
        confirmButtonText: "Restore",
        confirmButtonColor: "#198754",
      });

      if (!result.isConfirmed) {
        return;
      }

      try {
        await api.post(
          `/files/restore/${id}`,
          {},
          {
            headers: getAuthHeaders(),
          }
        );

        Swal.fire({
          icon: "success",
          title: "File Restored",
          text: "The file has been restored to My Files.",
          timer: 1500,
          showConfirmButton: false,
        });

        await refreshAfterMutation();
      } catch (error) {
        console.error(error);
        Swal.fire({
          icon: "error",
          title: "Restore Failed",
          text: getErrorMessage(error, "Failed to restore file."),
          confirmButtonColor: "#dc3545",
        });
      }
    },
    [refreshAfterMutation]
  );

  const permanentDeleteFile = useCallback(async (file) => {
    if (!file || isDeleting) {
      return;
    }

    const result = await Swal.fire({
      title: "Delete Permanently?",
      text: "This action cannot be undone.",
      icon: "warning",
      showCancelButton: true,
      confirmButtonText: "Delete",
      confirmButtonColor: "#dc3545",
    });

    if (!result.isConfirmed) {
      return;
    }

    setIsDeleting(true);

    try {
      await api.delete(
        `/files/permanent-delete/${file.id}`,
        {
          headers: getAuthHeaders(),
        }
      );

      Swal.fire({
        icon: "success",
        title: "File Deleted",
        text: "The file has been permanently deleted.",
        timer: 1500,
        showConfirmButton: false,
      });

      await refreshAfterMutation();
    } catch (error) {
      console.error(error);
      Swal.fire({
        icon: "error",
        title: "Permanent Delete Failed",
        text: getErrorMessage(error, "Failed to permanently delete file."),
        confirmButtonColor: "#dc3545",
      });
    } finally {
      setIsDeleting(false);
    }
  }, [
    isDeleting,
    refreshAfterMutation,
  ]);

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
            <h2 className="page-title">Recycle Bin</h2>
            <p className="page-subtitle">Restore archived files or permanently remove them.</p>
          </div>
        </div>

        <div className="row g-2 toolbar">
          <div className="col-12 col-lg-8">
            <input
              type="text"
              className="form-control"
              placeholder="Search archived files..."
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
                    <th>Size</th>
                    <th>Encrypted Status</th>
                    <th>Archived Date</th>
                    <th className="recycle-actions-column">Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {files.length > 0 ? (
                    files.map((file) => (
                      <tr key={file.id}>
                        <td>{file.fileName}</td>
                        <td>{file.fileSize.toLocaleString()}</td>
                        <td>
                          {file.isEncrypted ? (
                            <span className="status-text status-success">Encrypted</span>
                          ) : (
                            <span className="status-text status-muted">
                              Not Encrypted
                            </span>
                          )}
                        </td>
                        <td>{new Date(file.uploadedAt).toLocaleString()}</td>
                        <td>
                          <div className="table-actions">
                            {canModifyFiles ? (
                              <>
                                <button
                                  className="btn btn-success btn-sm text-nowrap recycle-action-button"
                                  onClick={() => restoreFile(file.id)}
                                >
                                  <i className="bi bi-arrow-counterclockwise" aria-hidden="true"></i>
                                  Restore
                                </button>

                                <button
                                  className="btn btn-danger btn-sm text-nowrap recycle-action-button"
                                  onClick={() => permanentDeleteFile(file)}
                                >
                                  <i className="bi bi-trash" aria-hidden="true"></i>
                                  Permanent Delete
                                </button>
                              </>
                            ) : (
                              <span className="text-muted">Read only</span>
                            )}
                          </div>
                        </td>
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td colSpan="5" className="text-center py-4">
                        <div className="empty-state">
                          <span className="empty-state-icon">
                            <i className="bi bi-archive" aria-hidden="true"></i>
                          </span>
                          <p className="empty-state-title">Recycle bin is empty</p>
                          <p className="empty-state-text">Archived files will appear here.</p>
                        </div>
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <nav className="mt-3" aria-label="Recycle bin pagination">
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

      </div>
    </>
  );
}

export default RecycleBin;
