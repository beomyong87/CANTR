using System;
using System.Collections.Generic; // [수정] List를 사용하기 위해 추가된 네임스페이스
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

        public bool InitializeAndOpen(int channelIndex, uint baudrate = 500000)
        {
            if (_xlDriver.XL_OpenDriver() != XLDefine.XL_Status.XL_SUCCESS) return false;

            XLClass.xl_driver_config config = new XLClass.xl_driver_config();
            _xlDriver.XL_GetDriverConfig(ref config);

            // [수정 1] 시프트(<<) 연산 제거. 최신 API는 이미 Mask 값이 계산되어 있습니다.
            _accessMask = config.channel[channelIndex].channelMask;
            UInt64 permissionMask = _accessMask;

            if (_xlDriver.XL_OpenPort(ref _portHandle, "FastCanTool", _accessMask, ref permissionMask, 256, XLDefine.XL_InterfaceVersion.XL_INTERFACE_VERSION, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN) != XLDefine.XL_Status.XL_SUCCESS) return false;

            // [수정 2] 구버전 RequestBaudrate 대신 최신 함수 SetChannelBitrate 사용
            _xlDriver.XL_CanSetChannelBitrate(_portHandle, _accessMask, baudrate);

            _xlDriver.XL_SetNotification(_portHandle, ref _eventHandle, 1);

            return _xlDriver.XL_ActivateChannel(_portHandle, _accessMask, XLDefine.XL_BusTypes.XL_BUS_TYPE_CAN, XLDefine.XL_AC_Flags.XL_ACTIVATE_NONE) == XLDefine.XL_Status.XL_SUCCESS;
        }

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

            while (status != XLDefine.XL_Status.XL_ERR_QUEUE_IS_EMPTY)
            {
                int eventCount = 1;

                // [수정 3] 최신 Vector API의 List 요구사항 반영
                List<XLClass.xl_event> eventList = new List<XLClass.xl_event>();

                // ref 대신 out을 사용하고, 단일 객체 대신 List를 넘김
                status = _xlDriver.XL_Receive(_portHandle, out eventCount, ref eventList);

                if (status == XLDefine.XL_Status.XL_SUCCESS && eventList != null)
                {
                    // 리스트에 담겨온 메시지들을 하나씩 처리
                    foreach (var xlEvent in eventList)
                    {
                        if (xlEvent.tag == XLDefine.XL_EventTags.XL_RECEIVE_MSG)
                        {
                            uint id = xlEvent.tagData.can_Msg.id & 0x1FFFFFFF;
                            CanMessage msg = new CanMessage(channelNum, "RX", id, "", xlEvent.tagData.can_Msg.dlc, xlEvent.tagData.can_Msg.data);
                            onMessageReceived?.Invoke(msg);
                        }
                    }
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