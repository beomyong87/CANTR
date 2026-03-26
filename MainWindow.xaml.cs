using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace CANTR
{
    public partial class MainWindow : Window
    {
        private ObservableCollection<CanMessage> _traceLogsCh1 = new ObservableCollection<CanMessage>();
        private ObservableCollection<CanMessage> _traceLogsCh2 = new ObservableCollection<CanMessage>();

        private ConcurrentQueue<CanMessage> _messageQueue = new ConcurrentQueue<CanMessage>();
        private System.Windows.Threading.DispatcherTimer _uiUpdateTimer;

        private VectorHardware[] _vectorHwList = new VectorHardware[3];
        private CanChannelConfig[] _channelConfigs = new CanChannelConfig[3];

        private CancellationTokenSource _simCts;

        public MainWindow()
        {
            InitializeComponent();
            TraceDataGrid.ItemsSource = _traceLogsCh1;
            TraceDataGrid2.ItemsSource = _traceLogsCh2;

            _uiUpdateTimer = new System.Windows.Threading.DispatcherTimer();
            _uiUpdateTimer.Interval = TimeSpan.FromMilliseconds(50);
            _uiUpdateTimer.Tick += UpdateTraceUI;

            for (int i = 0; i < 3; i++)
            {
                _vectorHwList[i] = new VectorHardware();
                _channelConfigs[i] = new CanChannelConfig { IsEnabled = (i == 0), HwIndex = i, Baudrate = 500000 };
            }
        }

        private void BtnHwSetup_Click(object sender, RoutedEventArgs e)
        {
            if (BtnToggleCan.IsChecked == true) { MessageBox.Show("CAN 통신 중에는 설정을 변경할 수 없습니다.", "경고"); return; }
            HardwareSetupWindow setupWin = new HardwareSetupWindow(_channelConfigs);
            setupWin.Owner = this;
            if (setupWin.ShowDialog() == true) { _channelConfigs = setupWin.ChannelConfigs; MessageBox.Show("멀티 채널 하드웨어 설정이 저장되었습니다.", "설정 완료"); }
        }

        private void BtnToggleCan_Click(object sender, RoutedEventArgs e)
        {
            if (BtnToggleCan.IsChecked == true)
            {
                BtnToggleCan.Content = "⏹ CAN 정지";
                BtnToggleCan.Foreground = System.Windows.Media.Brushes.Red;
                _uiUpdateTimer.Start();

                bool isAnyHwConnected = false;

                for (int i = 0; i < 3; i++)
                {
                    if (_channelConfigs[i].IsEnabled)
                    {
                        if (_vectorHwList[i].InitializeAndOpen(_channelConfigs[i].HwIndex, _channelConfigs[i].Baudrate))
                        {
                            isAnyHwConnected = true;
                            int chNum = i + 1;
                            _vectorHwList[i].StartReceiving(chNum, (msg) => _messageQueue.Enqueue(msg));
                        }
                    }
                }

                if (!isAnyHwConnected)
                {
                    _simCts = new CancellationTokenSource();
                    Task.Run(() =>
                    {
                        Random rand = new Random();
                        uint[] dummyIds = { 0x100, 0x200, 0x350, 0x7DF };
                        while (!_simCts.Token.IsCancellationRequested)
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                if (_channelConfigs[i].IsEnabled)
                                {
                                    byte[] data = new byte[8];
                                    rand.NextBytes(data);
                                    CanMessage mockMsg = new CanMessage(i + 1, "RX", dummyIds[rand.Next(4)], "SimData", 8, data);
                                    _messageQueue.Enqueue(mockMsg);
                                }
                            }
                            Thread.Sleep(500); // 눈 아프지 않게 시뮬레이션 속도 조금 늦춤
                        }
                    });
                }
            }
            else
            {
                BtnToggleCan.Content = "▶ CAN 재생";
                BtnToggleCan.Foreground = System.Windows.Media.Brushes.Black;
                for (int i = 0; i < 3; i++) _vectorHwList[i].Close();
                _simCts?.Cancel();
                _uiUpdateTimer.Stop();
            }
        }

        private void BtnLoadDbc_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "DBC Files (*.dbc)|*.dbc|All files (*.*)|*.*";
            if (openFileDialog.ShowDialog() == true) ParseAndLoadDbc(openFileDialog.FileName);
        }

        private void ParseAndLoadDbc(string filePath)
        {
            try
            {
                string[] lines = File.ReadAllLines(filePath);
                DbcTreeView.Items.Clear();
                System.Windows.Controls.TreeViewItem rootItem = new System.Windows.Controls.TreeViewItem();
                rootItem.Header = Path.GetFileName(filePath);
                rootItem.IsExpanded = true;
                rootItem.FontWeight = FontWeights.Bold;

                foreach (string line in lines)
                {
                    if (line.StartsWith("BO_ "))
                    {
                        string[] parts = line.Split(new char[] { ' ', ':' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 4 && uint.TryParse(parts[1], out uint id) && int.TryParse(parts[3], out int dlc))
                        {
                            System.Windows.Controls.TreeViewItem msgItem = new System.Windows.Controls.TreeViewItem();
                            msgItem.Header = $"{parts[2]} (0x{id:X}) - DLC: {dlc}";
                            rootItem.Items.Add(msgItem);
                        }
                    }
                }
                DbcTreeView.Items.Add(rootItem);
            }
            catch (Exception ex) { MessageBox.Show($"오류: {ex.Message}"); }
        }

        // ==========================================
        // ★ IG 팝업창 연동 ★
        // ==========================================
        private void BtnOpenIg_Click(object sender, RoutedEventArgs e)
        {
            // IG 창에 하드웨어 배열과 메세지 큐를 넘겨서, 메인 Trace 창에도 송신 데이터가 뜨게 만듭니다.
            IgWindow igWin = new IgWindow(_vectorHwList, _channelConfigs, _messageQueue);
            igWin.Owner = this;
            igWin.Show(); // 모달(ShowDialog)이 아니라 Show()로 띄워야 메인창과 동시에 조작 가능!
        }

        private void BtnClearTrace_Click(object sender, RoutedEventArgs e)
        {
            _traceLogsCh1.Clear();
            _traceLogsCh2.Clear();
        }

        private void MenuExit_Click(object sender, RoutedEventArgs e) { this.Close(); }

        private void UpdateTraceUI(object sender, EventArgs e)
        {
            while (_messageQueue.TryDequeue(out CanMessage msg))
            {
                if (msg.Channel == 1)
                {
                    _traceLogsCh1.Add(msg);
                    if (_traceLogsCh1.Count > 2000) _traceLogsCh1.RemoveAt(0);
                }
                else if (msg.Channel == 2)
                {
                    _traceLogsCh2.Add(msg);
                    if (_traceLogsCh2.Count > 2000) _traceLogsCh2.RemoveAt(0);
                }
            }

            if (_traceLogsCh1.Count > 0) TraceDataGrid.ScrollIntoView(_traceLogsCh1[_traceLogsCh1.Count - 1]);
            if (_traceLogsCh2.Count > 0) TraceDataGrid2.ScrollIntoView(_traceLogsCh2[_traceLogsCh2.Count - 1]);
        }

        protected override void OnClosed(EventArgs e)
        {
            for (int i = 0; i < 3; i++) _vectorHwList[i].Close();
            _simCts?.Cancel();
            base.OnClosed(e);
        }
    }
}