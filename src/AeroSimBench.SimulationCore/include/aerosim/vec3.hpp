#pragma once

#include <cmath>

namespace aerosim {

/**
 * Tiny 3-vector for position, velocity, and forces in a simple flat-Earth frame.
 *
 * Convention (educational, civilian):
 * - +Z is **up** (altitude increases with +z).
 * - Thrust from a multirotor is modeled as acting along +Z when the vehicle is "nailed" to
 *   vertical hover (no tilt dynamics in this beginner model).
 */
struct Vec3 {
    double x{0};
    double y{0};
    double z{0};

    Vec3() = default;
    Vec3(double ax, double ay, double az)
        : x(ax)
        , y(ay)
        , z(az)
    {
    }

    Vec3 operator+(const Vec3& o) const { return {x + o.x, y + o.y, z + o.z}; }
    Vec3 operator-(const Vec3& o) const { return {x - o.x, y - o.y, z - o.z}; }
    Vec3 operator*(double s) const { return {x * s, y * s, z * s}; }

    Vec3& operator+=(const Vec3& o)
    {
        x += o.x;
        y += o.y;
        z += o.z;
        return *this;
    }

    /** Euclidean length (speed when this vector is velocity). */
    double length() const { return std::sqrt(x * x + y * y + z * z); }
};

inline Vec3 operator*(double s, const Vec3& v) { return v * s; }

} // namespace aerosim
