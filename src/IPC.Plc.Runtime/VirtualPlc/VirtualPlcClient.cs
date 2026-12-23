/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.VirtualPlc
* 项目描述 ：
* 类 名 称 ：VirtualPlcClient
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.VirtualPlc
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.VirtualPlc
{
    
    
    
    
    
    
    
    
    
    /// <summary>使用进程内存模拟 PLC。同一主机名的客户端共享点位数据。 Simulates a PLC in process memory. Clients with the same host name share tag data.</summary>
    public sealed class VirtualPlcClient : IHaGuardedWriteClient, IPlcClient, IAsyncPlcClient, IPlcBatchReadClient, IAsyncPlcBatchReadClient
    {
        private static readonly object StoreLock = new object();
        private static readonly Dictionary<string, Dictionary<string, object>> Stores = new Dictionary<string, Dictionary<string, object>>();

        private readonly PlcConnectionOptions _options;
        private readonly string _storeKey;
        private bool _connected;

        /// <summary>指定虚拟 PLC 的内存数据区。 Selects the in-memory store for a virtual PLC.</summary>
        /// <param name="options">Host 作为数据区名称，留空时使用 default。 Host identifies the store. A blank host selects the default store.</param>
        public VirtualPlcClient(PlcConnectionOptions options)
        {
            _options = options ?? new PlcConnectionOptions();
            _storeKey = string.IsNullOrWhiteSpace(_options.Host) ? "default" : _options.Host.Trim();
        }

        /// <summary>当前客户端是否已连接到内存数据区。 Whether this client is connected to its in-memory store.</summary>
        public bool IsConnected
        {
            get { return _connected; }
        }

        /// <summary>当前客户端使用的虚拟 PLC 协议。 The virtual PLC protocol used by this client.</summary>
        public PlcProtocol Protocol
        {
            get { return PlcProtocol.VirtualPlc; }
        }

        /// <summary>打开虚拟 PLC 数据区，首次连接时创建该数据区。 Opens the virtual PLC store, creating it on the first connection.</summary>
        public void Connect()
        {
            lock (StoreLock)
            {
                if (!Stores.ContainsKey(_storeKey))
                    Stores[_storeKey] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            }

            _connected = true;
        }

        /// <summary>打开虚拟 PLC 数据区，首次连接时创建该数据区。 Opens the virtual PLC store, creating it on the first connection.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>连接准备就绪时完成的任务。 A task that completes when the connection is ready.</returns>
        public ValueTask ConnectAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Connect();
            return ValueTask.CompletedTask;
        }

        /// <summary>断开客户端，保留共享数据区的内容。 Disconnects the client while retaining the shared store contents.</summary>
        public void Disconnect()
        {
            _connected = false;
        }

        /// <summary>断开客户端，保留共享数据区的内容。 Disconnects the client while retaining the shared store contents.</summary>
        /// <param name="cancellationToken">接口保留的取消令牌，断开流程不会中断。 Token reserved for interface compatibility. Disconnection runs to completion.</param>
        /// <returns>断开后完成的任务。 A task that completes on disconnection.</returns>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            return ValueTask.CompletedTask;
        }

        /// <summary>读取内存点位。未写入的地址返回所需类型的默认值。 Reads a tag from memory. An unwritten address returns the default for the requested type.</summary>
        /// <param name="address">非空的虚拟点位名，忽略大小写。 A nonempty, case-insensitive virtual tag name.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">标量填 1，数组填元素数。 Use 1 for scalars and the element count for arrays.</param>
        /// <param name="elementOffset">从 0 开始的数组元素偏移。标量请填 0。 Zero-based array element offset. Use 0 for scalars.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            EnsureConnected();
            string key = NormalizeAddress(address);
            object? storedValue = null;

            lock (StoreLock)
            {
                Dictionary<string, object> store = Stores[_storeKey];
                store.TryGetValue(key, out storedValue);
            }

            object value = ConvertForRead(storedValue, dataType, elementCount, elementOffset);
            return new PlcReadResult(0, dataType.ToString(), value);
        }

        /// <summary>读取内存点位。未写入的地址返回所需类型的默认值。 Reads a tag from memory. An unwritten address returns the default for the requested type.</summary>
        /// <param name="address">非空的虚拟点位名，忽略大小写。 A nonempty, case-insensitive virtual tag name.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">标量填 1，数组填元素数。 Use 1 for scalars and the element count for arrays.</param>
        /// <param name="elementOffset">从 0 开始的数组元素偏移。标量请填 0。 Zero-based array element offset. Use 0 for scalars.</param>
        /// <param name="cancellationToken">操作前检查的取消令牌。 Cancellation token checked before the operation.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public ValueTask<PlcReadResult> ReadAsync(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<PlcReadResult>(Read(address, dataType, elementCount, elementOffset));
        }

        /// <summary>在同一次加锁期间读取多个内存点位并逐项记录结果。 Reads multiple in-memory tags under one lock and records individual results.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            List<PlcBatchReadResult> results = new List<PlcBatchReadResult>(requests?.Count ?? 0);
            if (requests == null || requests.Count == 0)
                return results;

            EnsureConnected();
            lock (StoreLock)
            {
                Dictionary<string, object> store = Stores[_storeKey];
                for (int i = 0; i < requests.Count; i++)
                {
                    PlcBatchReadRequest request = requests[i] ?? new PlcBatchReadRequest(string.Empty, PlcDataType.Int16, 1, 0);
                    try
                    {
                        string key = NormalizeAddress(request.Address);
                        store.TryGetValue(key, out object? storedValue);
                        object value = ConvertForRead(storedValue, request.DataType, request.ElementCount, request.ElementOffset);
                        results.Add(PlcBatchReadResult.FromSuccess(
                            request,
                            new PlcReadResult(0, request.DataType.ToString(), value)));
                    }
                    catch (Exception ex)
                    {
                        results.Add(PlcBatchReadResult.FromFailure(request, ex.Message, PlcReadFailureScope.Tag));
                    }
                }
            }
            return results;
        }

        /// <summary>在同一次加锁期间读取多个内存点位并逐项记录结果。 Reads multiple in-memory tags under one lock and records individual results.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <param name="cancellationToken">操作前检查的取消令牌。 Cancellation token checked before the operation.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<IList<PlcBatchReadResult>>(ReadMany(requests));
        }

        /// <summary>写入内存点位。局部更新数组时保留范围外的元素。 Writes an in-memory tag, preserving elements outside a partial array update.</summary>
        /// <param name="address">非空的虚拟点位名，忽略大小写。 A nonempty, case-insensitive virtual tag name.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">从 0 开始的数组元素偏移。标量请填 0。 Zero-based array element offset. Use 0 for scalars.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            EnsureConnected();
            string key = NormalizeAddress(address);
            object value = ParseValue(dataType, valueText);
            PlcHaWrite.BeforeSegment();

            lock (StoreLock)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(elementOffset);
                var store = Stores[_storeKey];
                store.TryGetValue(key, out object? previous);
                if (value is Array || previous is Array || elementOffset != 0)
                {
                    Array? input = value as Array;
                    int count = input?.Length ?? 1;
                    int oldLength = previous is Array old ? old.Length : previous == null ? 0 : 1;
                    int length = Math.Max(oldLength, checked(elementOffset + count));
                    Type type = input?.GetType().GetElementType() ?? value.GetType();
                    Array updated = Array.CreateInstance(type!, length);
                    for (int i = 0; i < oldLength; i++)
                        if (i < elementOffset || i >= elementOffset + count)
                            updated.SetValue(ConvertScalar(previous is Array items ? items.GetValue(i) : previous, ArrayElementType(dataType)), i);
                    if (input != null)
                        Array.Copy(input, 0, updated, elementOffset, count);
                    else
                        updated.SetValue(value, elementOffset);
                    value = updated;
                }
                store[key] = value;
            }
        }

        /// <summary>写入内存点位。局部更新数组时保留范围外的元素。 Writes an in-memory tag, preserving elements outside a partial array update.</summary>
        /// <param name="address">非空的虚拟点位名，忽略大小写。 A nonempty, case-insensitive virtual tag name.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">从 0 开始的数组元素偏移。标量请填 0。 Zero-based array element offset. Use 0 for scalars.</param>
        /// <param name="cancellationToken">操作前检查的取消令牌。 Cancellation token checked before the operation.</param>
        /// <returns>写入完成时结束的任务。 A task that completes when the write finishes.</returns>
        public ValueTask WriteAsync(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(address, dataType, valueText, elementOffset);
            return ValueTask.CompletedTask;
        }

        /// <summary>断开虚拟 PLC 客户端，保留内存数据。 Disconnects the virtual PLC client while retaining in-memory data.</summary>
        public void Dispose()
        {
            Disconnect();
        }

        private void EnsureConnected()
        {
            if (!_connected)
                throw new InvalidOperationException("Virtual PLC is not connected.");
        }

        private static string NormalizeAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
                throw new ArgumentException("Address cannot be empty.", "address");
            return address.Trim();
        }

        private static object ConvertForRead(object? storedValue, PlcDataType dataType, int elementCount, int elementOffset)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(elementOffset);
            if (storedValue == null)
                return CreateDefaultValue(dataType, elementCount);

            if (PlcDataTypeHelper.IsArray(dataType))
                return ConvertToArray(storedValue, dataType, Math.Max(1, elementCount), elementOffset);

            if (storedValue is Array items)
                return ConvertScalar(elementOffset < items.Length ? items.GetValue(elementOffset) : null, dataType);
            return ConvertScalar(elementOffset == 0 ? storedValue : null, dataType);
        }

        private static object CreateDefaultValue(PlcDataType dataType, int elementCount)
        {
            if (PlcTemporal.IsTemporal(dataType)) return PlcTemporal.DefaultText(dataType);
            if (PlcDataTypeHelper.IsArray(dataType))
                return PlcDataTypeHelper.CreateArray(dataType, Math.Max(1, elementCount));

            switch (dataType)
            {
                case PlcDataType.Bool:
                case PlcDataType.Coil:
                case PlcDataType.DiscreteInput:
                    return false;
                case PlcDataType.Int8: return (sbyte)0;
                case PlcDataType.Byte:
                case PlcDataType.UInt8: return (byte)0;
                case PlcDataType.Int16:
                    return (short)0;
                case PlcDataType.UInt16:
                    return (ushort)0;
                case PlcDataType.Int32:
                    return 0;
                case PlcDataType.UInt32:
                    return (uint)0;
                case PlcDataType.Int64:
                    return (long)0;
                case PlcDataType.UInt64:
                    return (ulong)0;
                case PlcDataType.Float:
                    return 0F;
                case PlcDataType.Double:
                    return 0D;
                case PlcDataType.String:
                    return string.Empty;
                default:
                    return string.Empty;
            }
        }

        private static Array ConvertToArray(object storedValue, PlcDataType dataType, int count, int offset)
        {
            Array result = PlcDataTypeHelper.CreateArray(dataType, count);
            List<object> values = ToObjectList(storedValue);

            for (int i = 0; i < count; i++)
            {
                object? item = i < values.Count - offset ? values[offset + i] : null;
                result.SetValue(ConvertScalar(item, ArrayElementType(dataType)), i);
            }

            return result;
        }

        private static List<object> ToObjectList(object? value)
        {
            List<object> values = new List<object>();
            if (value == null)
                return values;

            if (value is string text)
            {
                values.Add(text);
                return values;
            }

            if (value is IEnumerable enumerable)
            {
                foreach (object? item in enumerable)
                    values.Add(item ?? string.Empty);
                return values;
            }

            values.Add(value);
            return values;
        }

        private static PlcDataType ArrayElementType(PlcDataType dataType)
        {
            switch (dataType)
            {
                case PlcDataType.Int8Array: return PlcDataType.Int8;
                case PlcDataType.UInt8Array: return PlcDataType.UInt8;
                case PlcDataType.ByteArray: return PlcDataType.Byte;
                case PlcDataType.BoolArray:
                    return PlcDataType.Bool;
                case PlcDataType.Int16Array:
                    return PlcDataType.Int16;
                case PlcDataType.UInt16Array:
                    return PlcDataType.UInt16;
                case PlcDataType.Int32Array:
                    return PlcDataType.Int32;
                case PlcDataType.UInt32Array:
                    return PlcDataType.UInt32;
                case PlcDataType.Int64Array:
                    return PlcDataType.Int64;
                case PlcDataType.UInt64Array:
                    return PlcDataType.UInt64;
                case PlcDataType.FloatArray:
                    return PlcDataType.Float;
                case PlcDataType.DoubleArray:
                    return PlcDataType.Double;
                case PlcDataType.CoilArray:
                    return PlcDataType.Coil;
                case PlcDataType.DiscreteInputArray:
                    return PlcDataType.DiscreteInput;
                default:
                    return dataType;
            }
        }

        private static object ParseValue(PlcDataType dataType, string valueText)
        {
            if (PlcDataTypeHelper.IsArray(dataType))
            {
                string[] parts = SplitValues(valueText);
                Array values = PlcDataTypeHelper.CreateArray(dataType, Math.Max(1, parts.Length));
                PlcDataType elementType = ArrayElementType(dataType);
                for (int i = 0; i < values.Length; i++)
                    values.SetValue(ConvertScalar(parts[i], elementType), i);
                return values;
            }

            return ConvertScalar(valueText, dataType);
        }

        private static string[] SplitValues(string valueText)
        {
            if (string.IsNullOrWhiteSpace(valueText))
                return new[] { string.Empty };

            return valueText.Split(new[] { ',', ';', '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static object ConvertScalar(object? value, PlcDataType dataType)
        {
            if (value == null)
                return CreateDefaultValue(dataType, 1);
            if (PlcTemporal.IsTemporal(dataType))
                return PlcTemporal.Normalize(dataType, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");

            switch (dataType)
            {
                case PlcDataType.Bool:
                case PlcDataType.Coil:
                case PlcDataType.DiscreteInput:
                    return ParseBool(value);
                case PlcDataType.Int8: return Convert.ToSByte(value, CultureInfo.InvariantCulture);
                case PlcDataType.Byte:
                case PlcDataType.UInt8: return Convert.ToByte(value, CultureInfo.InvariantCulture);
                case PlcDataType.Int16:
                    return Convert.ToInt16(value, CultureInfo.InvariantCulture);
                case PlcDataType.UInt16:
                    return Convert.ToUInt16(value, CultureInfo.InvariantCulture);
                case PlcDataType.Int32:
                    return Convert.ToInt32(value, CultureInfo.InvariantCulture);
                case PlcDataType.UInt32:
                    return Convert.ToUInt32(value, CultureInfo.InvariantCulture);
                case PlcDataType.Int64:
                    return Convert.ToInt64(value, CultureInfo.InvariantCulture);
                case PlcDataType.UInt64:
                    return Convert.ToUInt64(value, CultureInfo.InvariantCulture);
                case PlcDataType.Float:
                    return Convert.ToSingle(value, CultureInfo.InvariantCulture);
                case PlcDataType.Double:
                    return Convert.ToDouble(value, CultureInfo.InvariantCulture);
                case PlcDataType.String:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                default:
                    throw new ArgumentOutOfRangeException("dataType");
            }
        }

        private static bool ParseBool(object value)
        {
            if (value is bool)
                return (bool)value;

            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            text = text.Trim();
            if (string.Equals(text, "1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "yes", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(text, "0", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "no", StringComparison.OrdinalIgnoreCase))
                return false;

            return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        }
    }
}
