import { useCallback, useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

function Departments() {
  const [departments, setDepartments] = useState([]);
  const [allDepartments, setAllDepartments] = useState([]);
  const [form, setForm] = useState({ 
    id: null, 
    departmentName: "",
    allowedDepartmentIds: []
  });
  const [isEditModalOpen, setIsEditModalOpen] = useState(false);

  const loadDepartments = useCallback(async () => {
    const response = await api.get("/departments", {
      headers: getAuthHeaders(),
    });

    const depts = response.data || [];
    setDepartments(depts);
    setAllDepartments(depts);
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    loadDepartments().catch(() => {
      Swal.fire("Error", "Failed to load departments.", "error");
    });
  }, [loadDepartments]);

  const openEditModal = async (department) => {
    try {
      const response = await api.get(`/departments/${department.id}`, {
        headers: getAuthHeaders(),
      });

      setForm({
        id: response.data.id,
        departmentName: response.data.departmentName,
        allowedDepartmentIds: response.data.allowedDepartmentIds || []
      });
      setIsEditModalOpen(true);
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Failed to load department details.", "error");
    }
  };

  const closeEditModal = () => {
    setForm({ id: null, departmentName: "", allowedDepartmentIds: [] });
    setIsEditModalOpen(false);
  };

  const submitDepartment = async (event) => {
    event.preventDefault();

    try {
      await api.post(
        "/departments",
        { departmentName: form.departmentName },
        { headers: getAuthHeaders() }
      );

      setForm({ id: null, departmentName: "", allowedDepartmentIds: [] });
      await loadDepartments();
      Swal.fire("Saved", "Department has been created.", "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Unable to create department.", "error");
    }
  };

  const updateDepartment = async (event) => {
    event.preventDefault();

    try {
      await api.put(
        `/departments/${form.id}`,
        { 
          departmentName: form.departmentName,
          allowedDepartmentIds: form.allowedDepartmentIds
        },
        { headers: getAuthHeaders() }
      );

      closeEditModal();
      await loadDepartments();
      Swal.fire("Saved", "Department has been updated.", "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Unable to update department.", "error");
    }
  };

  const deleteDepartment = async (department) => {
    const result = await Swal.fire({
      title: "Delete Department?",
      text: department.departmentName,
      icon: "warning",
      showCancelButton: true,
      confirmButtonText: "Delete",
      confirmButtonColor: "#dc3545",
    });

    if (!result.isConfirmed) {
      return;
    }

    try {
      await api.delete(`/departments/${department.id}`, {
        headers: getAuthHeaders(),
      });

      await loadDepartments();
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Unable to delete department.", "error");
    }
  };

  const toggleDepartmentPolicy = (deptId) => {
    setForm((currentForm) => {
      const isSelected = currentForm.allowedDepartmentIds.includes(deptId);
      
      return {
        ...currentForm,
        allowedDepartmentIds: isSelected
          ? currentForm.allowedDepartmentIds.filter(id => id !== deptId)
          : [...currentForm.allowedDepartmentIds, deptId]
      };
    });
  };

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Departments</h2>
            <p className="page-subtitle">Maintain department records and configure file sharing policies.</p>
          </div>
        </div>

        <form className="card mb-4" onSubmit={submitDepartment}>
          <div className="card-body">
            <div className="row g-2">
              <div className="col-md-8">
                <label className="form-label" htmlFor="departmentName">Department Name <span className="text-danger">*</span></label>
                <input
                  id="departmentName"
                  className="form-control"
                  placeholder="Department name"
                  value={form.departmentName}
                  onChange={(event) =>
                    setForm((currentForm) => ({
                      ...currentForm,
                      departmentName: event.target.value,
                    }))
                  }
                  required
                  disabled={form.id !== null}
                />
              </div>

              <div className="col-md-4 d-flex gap-2">
                <button className="btn btn-primary" type="submit" disabled={form.id !== null}>
                  <i className="bi bi-plus-circle" aria-hidden="true"></i>
                  Add Department
                </button>
              </div>
            </div>
          </div>
        </form>

        <div className="card">
          <div className="table-responsive">
            <table className="table table-striped table-hover align-middle mb-0">
              <thead className="table-light">
                <tr>
                  <th>Department</th>
                  <th>Total Employees</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {departments.map((department) => (
                  <tr key={department.id}>
                    <td>{department.departmentName}</td>
                    <td>{department.totalEmployees}</td>
                    <td>
                      <div className="table-actions">
                        <button
                          className="btn btn-sm btn-primary"
                          onClick={() => openEditModal(department)}
                        >
                          <i className="bi bi-pencil-square" aria-hidden="true"></i>
                          Edit
                        </button>
                        <button
                          className="btn btn-sm btn-danger"
                          onClick={() => deleteDepartment(department)}
                        >
                          <i className="bi bi-trash" aria-hidden="true"></i>
                          Delete
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}

                {departments.length === 0 && (
                  <tr>
                    <td colSpan="3" className="text-center py-4">
                      <div className="empty-state">
                        <span className="empty-state-icon">
                          <i className="bi bi-building" aria-hidden="true"></i>
                        </span>
                        <p className="empty-state-title">No departments found</p>
                        <p className="empty-state-text">Create a department to organize users.</p>
                      </div>
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      {/* Edit Department Modal */}
      {isEditModalOpen && (
        <div className="modal fade show" style={{ display: "block", backgroundColor: "rgba(0,0,0,0.5)" }} tabIndex="-1">
          <div className="modal-dialog">
            <div className="modal-content">
              <form onSubmit={updateDepartment}>
                <div className="modal-header">
                  <h5 className="modal-title">Edit Department</h5>
                  <button
                    type="button"
                    className="btn-close"
                    onClick={closeEditModal}
                    aria-label="Close"
                  ></button>
                </div>

                <div className="modal-body">
                  <div className="mb-3">
                    <label className="form-label" htmlFor="editDepartmentName">
                      Department Name <span className="text-danger">*</span>
                    </label>
                    <input
                      id="editDepartmentName"
                      className="form-control"
                      placeholder="Department name"
                      value={form.departmentName}
                      onChange={(event) =>
                        setForm((currentForm) => ({
                          ...currentForm,
                          departmentName: event.target.value,
                        }))
                      }
                      required
                    />
                  </div>

                  <div className="mb-3">
                    <label className="form-label">Sharing Policy</label>
                    <p className="text-muted small mb-2">
                      Select the departments that this department is allowed to share files with.
                    </p>
                    <div className="sharing-policy-checkboxes">
                      {allDepartments.map((dept) => (
                        <div key={dept.id} className="form-check">
                          <input
                            className="form-check-input"
                            type="checkbox"
                            id={`dept-${dept.id}`}
                            checked={form.allowedDepartmentIds.includes(dept.id)}
                            onChange={() => toggleDepartmentPolicy(dept.id)}
                          />
                          <label className="form-check-label" htmlFor={`dept-${dept.id}`}>
                            {dept.departmentName}
                          </label>
                        </div>
                      ))}
                    </div>

                    {/* Live Policy Summary */}
                    <div className="sharing-policy-summary">
                      <div className="sharing-policy-summary-header">
                        Current Sharing Policy
                      </div>
                      {form.allowedDepartmentIds.length > 0 ? (
                        <div className="sharing-policy-summary-body">
                          <strong>{form.departmentName || "This department"}</strong> can currently share files with:
                          <ul className="sharing-policy-list">
                            {form.allowedDepartmentIds.map((deptId) => {
                              const dept = allDepartments.find(d => d.id === deptId);
                              return dept ? (
                                <li key={deptId}>{dept.departmentName}</li>
                              ) : null;
                            })}
                          </ul>
                        </div>
                      ) : (
                        <div className="sharing-policy-summary-body text-muted">
                          This department is currently not allowed to share files with any department.
                        </div>
                      )}
                    </div>
                  </div>
                </div>

                <div className="modal-footer">
                  <button
                    type="button"
                    className="btn btn-secondary"
                    onClick={closeEditModal}
                  >
                    <i className="bi bi-x-lg" aria-hidden="true"></i>
                    Cancel
                  </button>
                  <button type="submit" className="btn btn-primary">
                    <i className="bi bi-check2" aria-hidden="true"></i>
                    Save Changes
                  </button>
                </div>
              </form>
            </div>
          </div>
        </div>
      )}
    </>
  );
}

export default Departments;
