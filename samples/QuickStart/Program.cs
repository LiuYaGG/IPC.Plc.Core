using IPC.Plc.Core;
using IPC.Runtime.Values;

// 此示例只访问进程内存中的虚拟设备，可以直接运行。
await using var manager = new PlcManager();
var device = manager.AddVirtualPlc("生产线模拟");
device.ScanRateMs = 1000;
var fast = device.AddGroup("快速采集", 500);
var count = fast.AddTag<int>("产量", "D0", scanRateMs: 200);
var temperature = fast.AddTag<float>("温度", "D10");
var running = device.AddTag<bool>("运行中", "M0");
var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

manager.ErrorOccurred += error => Console.Error.WriteLine(error.Message);
manager.DeviceStatusChanged += (_, e) => Console.WriteLine($"{e.DeviceName} {e.Status}");
manager.TagSampled += (_, e) =>
{
    if (e.Tag == count && e.Quality == TagQuality.Good) ready.TrySetResult(true);
};
manager.TagValueChanged += (_, e) =>
    Console.WriteLine($"{e.Timestamp:HH:mm:ss.fff} {e.DeviceName} {e.TagName} = {e.Value} [{e.Quality}]");

await manager.StartAsync();
try
{
    if (await Task.WhenAny(ready.Task, Task.Delay(5000)) != ready.Task)
        throw new TimeoutException("等待虚拟设备首次采集超时。");

    await WriteCheckedAsync(running, true);
    await WriteCheckedAsync(temperature, 26.5f);
    for (int i = 1; i <= 3; i++)
    {
        await WriteCheckedAsync(count, i);
        await Task.Delay(400);
        if (count.TryGetValue<int>(out int current))
            Console.WriteLine($"缓存中的产量为 {current}");
    }
}
finally
{
    await manager.StopAsync();
}

static async Task WriteCheckedAsync(PlcTag tag, object value)
{
    WriteResult result = await tag.WriteAsync(value);
    if (!result.Success) throw new InvalidOperationException(result.Error);
}
