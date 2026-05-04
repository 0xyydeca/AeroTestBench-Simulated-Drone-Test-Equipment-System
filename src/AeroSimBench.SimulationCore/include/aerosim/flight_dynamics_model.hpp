#pragma once

#include "environment_model.hpp"
#include "environment_state.hpp"
#include "vec3.hpp"
#include "vehicle_parameters.hpp"
#include "vehicle_state.hpp"

namespace aerosim {

/**
 * ## Simplified educational flight dynamics (point mass, flat Earth)
 *
 * **Assumptions (documented for students and reviewers):**
 * - **Flat Earth** with **+Z up**; `VehicleState::position.z` is **altitude** [m] above the origin plane.
 * - **No attitude** (no pitch/roll/yaw): thrust is always aligned with **+Z** like an idealized
 *   “thrust vectoring always vertical” multicopter toy model.
 * - **Gravity**: `F_g = (0, 0, -m * g)` with `g` from `EnvironmentState::gravity_m_s2`.
 * - **Drag**: quadratic law on **air-relative** velocity `v_air = v_vehicle - v_wind`:
 *   \f$ \mathbf{F}_d = -\tfrac{1}{2}\rho C_d A |\mathbf{v}_{air}|\,\mathbf{v}_{air}\f$
 *   (same implementation as `EnvironmentModel::drag_force`).
 * - **Integration**: explicit **Euler** (first-order): `v += a*dt`, `r += v*dt` after `a = F_net / m`.
 *   Large `dt` can go unstable—this is intentional teaching scope, not production GNC.
 * - **Ground**: inelastic stop at `z = 0` (no bounce); downward velocity is zeroed if the vehicle
 *   intersects the ground plane.
 * - **Battery**: coulombic-style **energy bucket**—electrical power scales with **normalized thrust**
 *   `u = T_z / T_max`, `P = u * P_peak`, `ΔSOC = -(P*dt)/E_batt` with SOC stored as **0..1** fraction
 *   (**multiply by 100** for a **0–100%** display matching common UX).
 * - **Temperature**: lumped node heated by electrical power and relaxed toward `ambient_temperature_c`.
 *
 * **Validation (safety rails for numeric blow-ups in student experiments):**
 * - Altitude `z` clamped to **≥ 0**.
 * - SOC clamped to **[0, 1]** (equivalent to **0..100%** when multiplied for display).
 * - Temperature clamped to **[-60 °C, +120 °C]** (broad “physical reasonableness”, not a part spec).
 * - Acceleration / velocity / position: if any component is **non-finite**, state is **soft-reset**
 *   on those channels to keep the sim from propagating NaNs.
 *
 * Civilian / educational use only — **no** weapons, targeting, or interception logic.
 */
class FlightDynamicsModel {
public:
    /**
     * One fixed-step update: forces → acceleration → velocity → position; then energy/thermal;
     * then validation clamps.
     *
     * @param motor_thrust_z_n upward thrust along +Z [N] (from your motor map / throttle).
     * @param dt fixed time step [s]; if `dt <= 0`, the call is a no-op.
     */
    void step(VehicleState& state, const VehicleParameters& params, const EnvironmentState& env,
        double motor_thrust_z_n, double dt);

    /** Last-step force bookkeeping (for tests and CSV extensions). */
    struct Diagnostics {
        Vec3 gravity_force{};
        Vec3 drag_force{};
        /// Sum of Z components of gravity + drag + thrust [N].
        double net_vertical_force_n{0};
        /// SOC decrement this step (negative means discharge), still in **0..1** units.
        double delta_battery_soc{0};
        /// Temperature change this step [°C].
        double delta_temperature_c{0};
    };

    const Diagnostics& last_diagnostics() const { return last_; }

private:
    EnvironmentModel env_{};
    Diagnostics last_{};

    static void clamp_altitude_and_vertical_velocity(VehicleState& state);
    static void apply_battery_and_thermal(
        VehicleState& state, const VehicleParameters& params, double motor_thrust_z_n, double dt);
    static void sanitize_kinematics(VehicleState& state);
    static void clamp_soc_and_temperature(VehicleState& state);
};

} // namespace aerosim
