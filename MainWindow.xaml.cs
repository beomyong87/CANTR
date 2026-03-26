using CANTR;
using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows;

namespace CANTR
{
    public partial class MainWindow : Window
    {
        private ObservableCollection<CanMessage> _traceLogs = new ObservableCollection<CanMessage>();
        private ConcurrentQueue<CanMessage> _messageQueue = new ConcurrentQueue<CanMessage>();
        private System.Windows.Threading.DispatcherTimer _uiUpdateTimer;

        // 우리가 만든 Vector 통신 객체 생성!
        private VectorHardware _vectorHw = new VectorHardware();

        public MainWindow()
        {
            InitializeComponent();
            TraceDataGrid.ItemsSource = _traceLogs;

            _uiUpdateTimer = new System.Windows.Threading.DispatcherTimer();
            _uiUpdateTimer.Interval = TimeSpan.FromMilliseconds(50);
            _uiUpdateTimer.Tick += UpdateTraceUI;
        }

        private void BtnStartChannel_Click(object sender, RoutedEventArgs e)
        {
            // Vector 하드웨어 0번 인덱스(채널1), 500kbps로 연결 시도
            if (_vectorHw.InitializeAndOpen(0, 500000))
            {
                _uiUpdateTimer.Start();
                // 연결 성공하면 데이터 수신 시작 (데이터가 들어오면 큐에 넣음)
                _vectorHw.StartReceiving(1, (msg) => _messageQueue.Enqueue(msg));
                MessageBox.Show("VN1630 채널 1 통신을 시작합니다!", "연결 성공");
            }
            else
            {
                MessageBox.Show("Vector 장비를 찾을 수 없거나 이미 사용 중입니다.", "에러");
            }
        }

        private void BtnStopChannel_Click(object sender, RoutedEventArgs e)
        {
            _vectorHw.Close();
            _uiUpdateTimer.Stop();
        }

        private void UpdateTraceUI(object sender, EventArgs e)
        {
            while (_messageQueue.TryDequeue(out CanMessage msg))
            {
                _traceLogs.Add(msg);
                if (_traceLogs.Count > 1000) _traceLogs.RemoveAt(0);
            }
            if (_traceLogs.Count > 0) TraceDataGrid.ScrollIntoView(_traceLogs[_traceLogs.Count - 1]);
        }

        private void DbcTreeView_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // TreeView 더블클릭 시 송신(TX) 창 띄우기 (임시 하드코딩)
            TxMessageWindow txWin = new TxMessageWindow(0x100, 8, "EngineData");
            txWin.Show();
        }

        protected override void OnClosed(EventArgs e)
        {
            _vectorHw.Close(); // 프로그램 꺼질 때 하드웨어 안전 종료
            base.OnClosed(e);
        }
    }
}