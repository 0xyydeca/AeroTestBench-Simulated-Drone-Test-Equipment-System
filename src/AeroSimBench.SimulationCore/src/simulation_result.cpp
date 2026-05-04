#include <aerosim/simulation_result.hpp>

namespace aerosim {

void SimulationResult::clear() { samples_.clear(); }

void SimulationResult::append(const SimulationSample& row) { samples_.push_back(row); }

} // namespace aerosim
