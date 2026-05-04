#pragma once

#include "simulation_result.hpp"

#include <string>

namespace aerosim {

/**
 * Writes `SimulationResult` to a UTF-8 CSV file for **Python/MATLAB/Excel** workflows.
 *
 * The schema is **stable** and documented in the first-row header so downstream scripts can rely
 * on column names (see `README.md` in this folder).
 */
class CsvResultWriter {
public:
    /** @return true on success */
    static bool write_csv(const std::string& path, const SimulationResult& result);
};

} // namespace aerosim
