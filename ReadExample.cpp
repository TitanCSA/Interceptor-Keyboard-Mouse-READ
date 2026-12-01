#include "Interceptor/NativeReadOutput.h"
#include <iostream>

int main() {
    try {
        for (const auto& device : InterceptorRead::ListDevices())
            std::cout << device.endpoint << ' ' << static_cast<unsigned>(device.type)
                      << ' ' << device.unit_id << '\n';
        for (const auto& input : InterceptorRead::Receive(1000))
            InterceptorRead::Send(input);
        return 0;
    } catch (const std::exception& error) {
        std::cerr << error.what() << '\n';
        return 1;
    }
}
