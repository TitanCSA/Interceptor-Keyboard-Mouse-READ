#pragma once
#include "ViewerBridge.h"

namespace Viewer {
void UpdateState(const InterceptorRead::Input& input, uint64_t sequence, VIEWER_DEVICE& state) noexcept;
}
