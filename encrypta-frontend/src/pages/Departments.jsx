import { useCallback, useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import api, { getAuthHeaders } from "../services/api";
import Swal from "sweetalert2";

function Departments() {
  const [departments, setDepartments] = useState([]);
  const [form, setForm] = useState({ id: null, departmentName: "" });

  const loadDepartments = useCallback(async () => {
    const response = await api.get("/departments", {
      headers: getAuthHeaders(),
    });

    setDepartments(response.data || []);
  }, []);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    loadDepartments().catch(() => {
      Swal.fire("Error", "Failed to load departments.", "error");
    });
  }, [loadDepartments]);

  const submitDepartment = async (event) => {
    event.preventDefault();

    try {
      if (form.id) {
        await api.put(
          `/departments/${form.id}`,
          { departmentName: form.departmentName },
          { headers: getAuthHeaders() }
        );
      } else {
        await api.post(
          "/departments",
          { departmentName: form.departmentName },
          { headers: getAuthHeaders() }
        );
      }

      setForm({ id: null, departmentName: "" });
      await loadDepartments();
      Swal.fire("Saved", "Department has been saved.", "success");
    } catch (error) {
      console.error(error);
      Swal.fire("Error", "Unable to save department.", "error");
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

  return (
    <>
      <Navbar />

      <div className="container mt-4">
        <div className="page-header">
          <div>
            <h2 className="page-title">Departments</h2>
            <p className="page-subtitle">Maintain department records used across user access.</p>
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
                />
              </div>

              <div className="col-md-4 d-flex gap-2">
                <button className="btn btn-primary" type="submit">
                  <i className="bi bi-check2-circle" aria-hidden="true"></i>
                  {form.id ? "Update Department" : "Add Department"}
                </button>

                {form.id && (
                  <button
                    className="btn btn-outline-secondary"
                    type="button"
                    onClick={() => setForm({ id: null, departmentName: "" })}
                  >
                    <i className="bi bi-x-lg" aria-hidden="true"></i>
                    Cancel
                  </button>
                )}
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
                          onClick={() =>
                            setForm({
                              id: department.id,
                              departmentName: department.departmentName,
                            })
                          }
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
    </>
  );
}

export default Departments;
