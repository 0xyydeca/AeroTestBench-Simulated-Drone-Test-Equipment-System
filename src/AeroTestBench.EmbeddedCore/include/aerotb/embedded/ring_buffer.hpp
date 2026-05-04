#pragma once

#include <array>
#include <cstddef>

namespace aerotb::embedded {

/// Fixed-capacity ring buffer (embedded-style bounded storage).
template <typename T, std::size_t Capacity>
class RingBuffer {
public:
    void push(const T& value)
    {
        slots_[head_] = value;
        head_ = (head_ + 1) % Capacity;
        if (count_ < Capacity)
            ++count_;
    }

    std::size_t count() const { return count_; }

    /// Newest element; undefined if empty.
    const T& newest() const { return slots_[(head_ + Capacity - 1) % Capacity]; }

    void clear()
    {
        head_ = 0;
        count_ = 0;
    }

private:
    std::array<T, Capacity> slots_{};
    std::size_t head_{0};
    std::size_t count_{0};
};

} // namespace aerotb::embedded
