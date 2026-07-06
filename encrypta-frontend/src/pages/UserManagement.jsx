import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

const PAGE_SIZE = 10;
const emptyForm = {
  id: null,
  fullName: "",
  email: "",
  password: "",
  roleId: "",
  departmentId: "",
  isActive: true,
};

function UserManagement() {
  const [users, setUsers] = useState([]);
  const [roles, setRoles] = useState([]);
  const [departments, setDepartments] = useState([]);
  const [form, setForm] = useState(emptyForm);
  const [searchInput, setSearchInput] = useState("");
  const [searchTerm, setSearchTerm] = useState("");
  const [roleFilter, setRoleFilter] = useState("");
  const [departmentFilter, setDepartmentFilter] = useState("");
  const [pageNumber, setPageNumber] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [showUserPassword, setShowUserPassword] = useState(false);
  const isMountedRef = useRef(true);
  const latestLoadRequestId = useRef(0);

  const queryParams = useMemo(
    () => ({
      pageNumber,
      pageSize: PAGE_SIZE,
      searchTerm,
      roleId: Number(roleFilter) || 0,
      departmentId: Number(departmentFilter) || 0,
    }),
    [departmentFilter, pageNumber, roleFilter, searchTerm]
  );

  const loadUsers = useCallback(async () => {
    const requestId = latestLoadRequestId.current + 1;
    latestLoadRequestId.current = requestId;

    if (isMountedRef.current) {
      setLoading(true);
    }

    try {
      const response = await api.get("/users", {
        params: queryParams,
        headers: getAuthHeaders(),
      });

      if (!isMountedRef.current || requestId !== latestLoadRequestId.current) {
        return;
      }

      setUsers(response.data.users || []);
      setTotalPages(Math.max(1, response.data.totalPages || 1));
    } catch (error) {
      console.error(error);
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        Swal.fire("Error", "Failed to load users.", "error");
      }
    } finally {
      if (isMountedRef.current && requestId === latestLoadRequestId.current) {
        setLoading(false);
      }
    }
  }, [queryParams]);

  useEffect(() => {
    isMountedRef.current = true;

    return () => {
      isMountedRef.current = false;
      latestLoadRequestId.current += 1;
    };
  }, []);

  useEffect(() => {
    const loadOptionsAndUsers = async () => {
      try {
        // Load roles and departments in parallel
        const [optionsResponse] = await Promise.all([
          api.get("/auth/registration-options", {
            headers: getAuthHeaders(),
          }),
        ]);

        setRoles(optionsResponse.data.roles || []);
        setDepartments(optionsResponse.data.departments || []);
      } catch (error) {
        console.error(error);
        Swal.fire("Error", "Failed to load roles and departments.", "error");
      }
    };

    loadOptionsAndUsers();
  }, []);

  useEffect(() => {
    loadUsers();
  }, [loadUsers]);

  // Debounce search input
  useEffect(() => {
    const timeoutId = window.setTimeout(() => {
      setSearchTerm(searchInput);
      setPageNumber(1);
    }, 300);

    return () => window.clearTimeout(timeoutId);
  }, [searchInput]);

  const handleChange = (event) => {
    setForm((currentForm) => ({
      ...currentForm,
      [event.target.name]: event.target.value,
    }));
  };

  const submitUser = async (event) => {
    event.preventDefault();

    const payload = {
      fullName: form.fullName,
      email: form.email,
      roleId: Number(form.roleId),
      departmentId: Number(form.departmentId),
      isActive: Boolean(form.isActive),
    };

    try {
      if (form.id) {
        await api.put(`/users/${form.id}`, payload, {
          headers: getAuthHeaders(),
        });
      } else {
        await api.post(
          "/users",
          {
            ...payload,
            password: form.password,
          },
          {
            headers: getAuthHeaders(),
          }
        );
      }

      setForm(emptyForm);
      await loadUsers();
      Swal.fire("Saved", "User has been saved.", "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Unable to save user.", "error");
    }
  };

  const editUser = (user) => {
    setForm({
      id: user.id,
      fullName: user.fullName,
      email: user.email,
      password: "",
      roleId: String(user.roleId),
      departmentId: String(user.departmentId),
      isActive: Boolean(user.isActive),
    });
  };

  const toggleUserStatus = async (user) => {
    const action = user.isActive ? "disable" : "enable";

    try {
      await api.post(`/users/${user.id}/${action}`, {}, {
        headers: getAuthHeaders(),
      });

      await loadUsers();
    } catch (error) {
      console.error(error);
      Swal.fire("Error", `Unable to ${action} user.`, "error");
    }
  };

  const resetPassword = async (user) => {
    const result = await Swal.fire({
      title: "Reset Password",
      html: `
        <label class="form-label d-block text-start" for="resetPasswordInput">
          New password for ${escapeHtml(user.fullName)}
        </label>
        <div class="input-group">
          <input id="resetPasswordInput" class="form-control" type="password" autocomplete="new-password" placeholder="Enter new password" />
          <button id="resetPasswordToggle" class="btn btn-outline-secondary" type="button" aria-label="Show password" title="Show password">
            <i id="resetPasswordToggleIcon" class="bi bi-eye" aria-hidden="true"></i>
          </button>
        </div>
      `,
      focusConfirm: false,
      didOpen: () => {
        const input = document.getElementById("resetPasswordInput");
        const toggle = document.getElementById("resetPasswordToggle");
        const icon = document.getElementById("resetPasswordToggleIcon");

        toggle?.addEventListener("click", () => {
          const isVisible = input.type === "text";
          input.type = isVisible ? "password" : "text";
          toggle.setAttribute("aria-label", isVisible ? "Show password" : "Hide password");
          toggle.setAttribute("title", isVisible ? "Show password" : "Hide password");
          icon.className = `bi ${isVisible ? "bi-eye" : "bi-eye-slash"}`;
          input.focus();
        });
      },
      preConfirm: () => {
        const password = document.getElementById("resetPasswordInput")?.value || "";

        if (!password) {
          Swal.showValidationMessage("Enter a new password.");
          return false;
        }

        return password;
      },
      showCancelButton: true,
      confirmButtonText: "Reset",
    });

    if (!result.isConfirmed || !result.value) {
      return;
    }

    try {
      await api.post(
        `/users/${user.id}/reset-password`,
        { password: result.value },
        { headers: getAuthHeaders() }
      );

      Swal.fire("Updated", "Password has been reset.", "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", getErrorMessage(error, "Unable to reset password."), "error");
    }
  };

  const updateSearch = (value) => {
    setSearchInput(value);
  };

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">User Management</h2>
            <p className="page-subtitle">Create users and manage access details.</p>
          </div>
        </div>

        <form className="card mb-4" onSubmit={submitUser}>
          <div className="card-body">
            <div className="row g-3">
              <div className="col-md-3">
                <label className="form-label" htmlFor="userFullName">Full Name <span className="text-danger">*</span></label>
                <input
                  id="userFullName"
                  className="form-control"
                  name="fullName"
                  placeholder="Full name"
                  value={form.fullName}
                  onChange={handleChange}
                  required
                />
              </div>

              <div className="col-md-3">
                <label className="form-label" htmlFor="userEmail">Username <span className="text-danger">*</span></label>
                <input
                  id="userEmail"
                  className="form-control"
                  name="email"
                  type="text"
                  placeholder="Username"
                  value={form.email}
                  onChange={handleChange}
                  required
                />
              </div>

              {!form.id && (
                <div className="col-md-3">
                  <label className="form-label" htmlFor="userPassword">Password <span className="text-danger">*</span></label>
                  <div className="input-group">
                    <input
                      id="userPassword"
                      className="form-control"
                      name="password"
                      type={showUserPassword ? "text" : "password"}
                      placeholder="Password"
                      value={form.password}
                      onChange={handleChange}
                      required
                    />
                    <button
                      className="btn btn-outline-secondary"
                      type="button"
                      onClick={() => setShowUserPassword((current) => !current)}
                      aria-label={showUserPassword ? "Hide password" : "Show password"}
                      title={showUserPassword ? "Hide password" : "Show password"}
                    >
                      <i className={`bi ${showUserPassword ? "bi-eye-slash" : "bi-eye"}`} aria-hidden="true"></i>
                    </button>
                  </div>
                </div>
              )}

              <div className="col-md-3">
                <label className="form-label" htmlFor="userRole">Role <span className="text-danger">*</span></label>
                <select
                  id="userRole"
                  className="form-select"
                  name="roleId"
                  value={form.roleId}
                  onChange={handleChange}
                  required
                >
                  <option value="">Role</option>
                  {roles.map((role) => (
                    <option key={role.id} value={role.id}>
                      {role.roleName}
                    </option>
                  ))}
                </select>
              </div>

              <div className="col-md-3">
                <label className="form-label" htmlFor="userDepartment">Department <span className="text-danger">*</span></label>
                <select
                  id="userDepartment"
                  className="form-select"
                  name="departmentId"
                  value={form.departmentId}
                  onChange={handleChange}
                  required
                >
                  <option value="">Department</option>
                  {departments.map((department) => (
                    <option key={department.id} value={department.id}>
                      {department.departmentName}
                    </option>
                  ))}
                </select>
              </div>

              {form.id && (
                <div className="col-md-3">
                  <label className="form-label" htmlFor="userStatus">Status</label>
                  <select
                    id="userStatus"
                    className="form-select"
                    name="isActive"
                    value={form.isActive ? "true" : "false"}
                    onChange={(event) =>
                      setForm((currentForm) => ({
                        ...currentForm,
                        isActive: event.target.value === "true",
                      }))
                    }
                  >
                    <option value="true">Active</option>
                    <option value="false">Inactive</option>
                  </select>
                </div>
              )}

              <div className="col-md-3 d-flex gap-2">
                <button className="btn btn-primary" type="submit">
                  <i className="bi bi-check2-circle" aria-hidden="true"></i>
                  {form.id ? "Update User" : "Add User"}
                </button>

                {form.id && (
                  <button
                    className="btn btn-outline-secondary"
                    type="button"
                    onClick={() => setForm(emptyForm)}
                  >
                    <i className="bi bi-x-lg" aria-hidden="true"></i>
                    Cancel
                  </button>
                )}
              </div>
            </div>
          </div>
        </form>

        <div className="row g-2 toolbar">
          <div className="col-md-6">
            <input
              className="form-control"
              placeholder="Search users..."
              value={searchInput}
              onChange={(event) => updateSearch(event.target.value)}
            />
          </div>

          <div className="col-md-3">
            <select
              className="form-select"
              value={roleFilter}
              onChange={(event) => {
                setRoleFilter(event.target.value);
                setPageNumber(1);
              }}
            >
              <option value="">All Roles</option>
              {roles.map((role) => (
                <option key={role.id} value={role.id}>
                  {role.roleName}
                </option>
              ))}
            </select>
          </div>

          <div className="col-md-3">
            <select
              className="form-select"
              value={departmentFilter}
              onChange={(event) => {
                setDepartmentFilter(event.target.value);
                setPageNumber(1);
              }}
            >
              <option value="">All Departments</option>
              {departments.map((department) => (
                <option key={department.id} value={department.id}>
                  {department.departmentName}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="card">
          <div className="table-responsive">
            <table className="table table-striped table-hover align-middle mb-0">
              <thead className="table-light">
                <tr>
                  <th>Name</th>
                  <th>Username</th>
                  <th>Role</th>
                  <th>Department</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr>
                    <td colSpan="6" className="text-center py-4">
                      <span className="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                      Loading users...
                    </td>
                  </tr>
                ) : users.length > 0 ? (
                  users.map((user) => {
                    const isAdministrator = user.roleName === "Administrator";

                    return (
                      <tr key={user.id}>
                        <td>{user.fullName}</td>
                        <td>{user.email}</td>
                        <td>
                          {isAdministrator ? (
                            <span className="fw-semibold">Administrator</span>
                          ) : (
                            user.roleName
                          )}
                        </td>
                        <td>{user.departmentName}</td>
                        <td>
                          <span className={`status-text ${user.isActive ? "status-success" : "status-muted"}`}>
                            {user.isActive ? "Active" : "Disabled"}
                          </span>
                        </td>
                        <td>
                          {isAdministrator ? (
                            <span className="text-muted">System account</span>
                          ) : (
                            <div className="table-actions">
                              <button className="btn btn-sm btn-primary" onClick={() => editUser(user)}>
                                <i className="bi bi-pencil-square" aria-hidden="true"></i>
                                Edit
                              </button>
                              <button
                                className={`btn btn-sm ${user.isActive ? "btn-warning" : "btn-success"}`}
                                onClick={() => toggleUserStatus(user)}
                              >
                                <i className={`bi ${user.isActive ? "bi-pause-circle" : "bi-play-circle"}`} aria-hidden="true"></i>
                                {user.isActive ? "Disable" : "Enable"}
                              </button>
                              <button className="btn btn-sm btn-outline-secondary" onClick={() => resetPassword(user)}>
                                <i className="bi bi-key" aria-hidden="true"></i>
                                Reset Password
                              </button>
                            </div>
                          )}
                        </td>
                      </tr>
                    );
                  })
                ) : (
                  <tr>
                    <td colSpan="6" className="text-center py-4">
                      <div className="empty-state">
                        <span className="empty-state-icon">
                          <i className="bi bi-people" aria-hidden="true"></i>
                        </span>
                        <p className="empty-state-title">No users found</p>
                        <p className="empty-state-text">Try adjusting the search or filters.</p>
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>

        <div className="d-flex justify-content-between align-items-center mt-3">
          <button
            className="btn btn-secondary"
            disabled={pageNumber === 1}
            onClick={() => setPageNumber(pageNumber - 1)}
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
            onClick={() => setPageNumber(pageNumber + 1)}
          >
            <i className="bi bi-chevron-right" aria-hidden="true"></i>
            Next
          </button>
        </div>
      </div>
    </>
  );
}

function escapeHtml(value) {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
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

export default UserManagement;
