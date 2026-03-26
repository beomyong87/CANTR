using CANTR;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using vxlapi_NET;

namespace CANTR
{
    public class VectorHardware
    {
        private XLDriver _xlDriver = new XLDriver();
        private int _portHandle = -1;
        private UInt64 _accessMask = 0;
        private int _eventHandle = -1;
        private CancellationTokenSource _rxCts;

        // 하드웨어 연결
        public bool InitializeAndOpen(int channelIndex, uint baudrate = 500000)
        {
            if (_xlDriver.XL_OpenDriver() != XLDefine.XL_Status.XL_SUCCESS) return false;

            XLClass.xl_driver_config config = new XLClass.xl_driver_config();
            _xlDriver.XL_GetDriverConfig(ref config);

            _accessMask = (UInt64)1 << config.channel[channelIndex].channelMask;
            UInt64 permissionMask = _accessMask;

            if (_xlDriver.XL_OpenPort(ref _portHandle, "FastCanTool", _accessMask, ref permissionMask, 256, XLDefine.XL_InterfaceVersion.XL_INTERFACE_VERSION, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN) != XLDefine.XL_Status.XL_SUCCESS) return false;

            _xlDriver.XL_CanRequestBaudrate(_portHandle, _accessMask, baudrate);
            _xlDriver.XL_SetNotification(_portHandle, ref _eventHandle, 1);

            return _xlDriver.XL_ActivateChannel(_portHandle, _accessMask, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN, XLDefine.XL_AC_Flags.XL_ACTIVATE_NONE) == XLDefine.XL_Status.XL_SUCCESS;
        }

        // 수신 대기 (이벤트 구동 방식)
        public void StartReceiving(int channelNum, Action<CanMessage> onMessageReceived)
        {
            _rxCts = new CancellationTokenSource();
            Task.Run(() =>
            {
                EventWaitHandle waitHandle = new EventWaitHandle(false, EventResetMode.AutoReset);
                waitHandle.SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(new IntPtr(_eventHandle), false);

                while (!_rxCts.Token.IsCancellationRequested)
                {
                    if (waitHandle.WaitOne(100))
                    {
                        ReadHardwareBuffer(channelNum, onMessageReceived);
                    }
                }
            });
        }

        private void ReadHardwareBuffer(int channelNum, Action<CanMessage> onMessageReceived)
        {
            XLDefine.XL_Status status = XLDefine.XL_Status.XL_SUCCESS;
            XLClass.xl_event xlEvent = new XLClass.xl_event();
            int eventCount = 1;

            while (status != XLDefine.XL_Status.XL_ERR_QUEUE_IS_EMPTY)
            {
                status = _xlDriver.XL_Receive(_portHandle, ref eventCount, ref xlEvent);
                if (status == XLDefine.XL_Status.XL_SUCCESS && xlEvent.tag == XLDefine.XL_EventTags.XL_RECEIVE_MSG)
                {
                    uint id = xlEvent.tagData.can_Msg.id & 0x1FFFFFFF;
                    CanMessage msg = new CanMessage(channelNum, "RX", id, "", xlEvent.tagData.can_Msg.dlc, xlEvent.tagData.can_Msg.data);
                    onMessageReceived?.Invoke(msg);
                }
            }
        }

        public void Close()
        {
            _rxCts?.Cancel();
            if (_portHandle != -1)
            {
                _xlDriver.XL_DeactivateChannel(_portHandle, _accessMask);
                _xlDriver.XL_ClosePort(_portHandle);
                _xlDriver.XL_CloseDriver();
            }
        }
    }
}
