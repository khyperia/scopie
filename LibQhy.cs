using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Scopie;

internal static unsafe partial class LibQhy
{
    public static void Check(uint errorCode, [CallerArgumentExpression(nameof(errorCode))] string expression = null!)
    {
        if (errorCode != 0)
            throw new Exception($"QHYCCD SDK returned code {(int)errorCode}: {expression}");
    }

    // [LibraryImport("qhyccd", EntryPoint = "_Z21ImgProcRotationMirrorPjS_S_S_PhS0_h")]
    // public static partial void ImgProcRotationMirror(uint* width, uint* height, uint* depth, uint* channels, byte* inbuf, byte* outbuf, byte flag);

    [LibraryImport("qhyccd")]
    public static partial void OutputQHYCCDDebug([MarshalAs(UnmanagedType.LPStr)] string strOutput);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDAutoDetectCamera([MarshalAs(UnmanagedType.I1)] bool enable);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDLogPath(sbyte* path);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDLogLevel(byte logLevel);

    // [LibraryImport("qhyccd")]
    // public static partial void SetQHYCCDLogFunction(@function<IntPtr> logFunction);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDBufferNumber(uint BufNumber);

    [LibraryImport("qhyccd")]
    public static partial void EnableQHYCCDMessage([MarshalAs(UnmanagedType.I1)] bool enable);

    [LibraryImport("qhyccd")]
    public static partial void set_histogram_equalization([MarshalAs(UnmanagedType.I1)] bool enable);

    [LibraryImport("qhyccd")]
    public static partial void EnableQHYCCDLogFile([MarshalAs(UnmanagedType.I1)] bool enable);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDArrayCamSync(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool onoff);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDSingleFrameTimeOut(IntPtr h, uint time);

    [LibraryImport("qhyccd")]
    [return: MarshalAs(UnmanagedType.LPStr)]
    public static partial string GetTimeStamp();

    [LibraryImport("qhyccd")]
    public static partial uint CheckQHYCCDDeviceDriverIO(uint series);

    [LibraryImport("qhyccd")]
    public static partial uint InitQHYCCDResource();

    [LibraryImport("qhyccd")]
    public static partial uint ReleaseQHYCCDResource();

    [LibraryImport("qhyccd")]
    public static partial uint ScanQHYCCD();

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDId(uint index, [Out] byte[] id);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDModel([MarshalAs(UnmanagedType.LPStr)] string id, [Out] byte[] model);

    [LibraryImport("qhyccd")]
    public static partial IntPtr OpenQHYCCD([MarshalAs(UnmanagedType.LPStr)] string id);

    [LibraryImport("qhyccd")]
    public static partial uint CloseQHYCCD(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDStreamMode(IntPtr handle, byte mode);

    [LibraryImport("qhyccd")]
    public static partial uint InitQHYCCD(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint IsQHYCCDControlAvailable(IntPtr handle, ControlId controlId);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDControlName(IntPtr handle, ControlId controlId, [Out] byte[] IDname);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDParam(IntPtr handle, ControlId controlId, double value);

    [LibraryImport("qhyccd")]
    public static partial double GetQHYCCDParam(IntPtr handle, ControlId controlId);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDParamMinMaxStep(IntPtr handle, ControlId controlId, out double min, out double max, out double step);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDResolution(IntPtr handle, uint x, uint y, uint xsize, uint ysize);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDMemLength(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint ExpQHYCCDSingleFrame(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDSingleFrame(IntPtr handle, out uint w, out uint h, out uint bpp, out uint channels, [Out] byte[] imgdata);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDSingleFrame_proc(IntPtr handle, uint* w, uint* h, uint* bpp, uint* channels, byte* imgdata, byte proc_overscan, uint proc_binx, uint proc_biny, byte proc_bin_avg);

    [LibraryImport("qhyccd")]
    public static partial void ParseGPSFromFrame(byte* imgdata, uint w, uint bpp, uint channels, uint* seqNumber, uint* latitude, uint* longitude, bool* gps_locked, ushort* year, byte* month, byte* day, byte* hour, byte* minute, byte* second);

    [LibraryImport("qhyccd")]
    public static partial uint CancelQHYCCDExposing(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint CancelQHYCCDExposingAndReadout(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint BeginQHYCCDLive(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDLiveFrame(IntPtr handle, out uint w, out uint h, out uint bpp, out uint channels, [Out] byte[] imgdata);

    [LibraryImport("qhyccd")]
    public static partial uint StopQHYCCDLive(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDPcieRecv(IntPtr handle, IntPtr data, int len, ulong timeout);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDPcieDDRNum(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial double GetQHYCCDDDRBufferValue(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDBinMode(IntPtr handle, uint wbin, uint hbin);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDBitsMode(IntPtr handle, uint bits);

    [LibraryImport("qhyccd")]
    public static partial uint ControlQHYCCDTemp(IntPtr handle, double targettemp);

    [LibraryImport("qhyccd")]
    public static partial uint ControlQHYCCDGuide(IntPtr handle, uint direction, ushort duration);

    [LibraryImport("qhyccd")]
    public static partial uint SendOrder2QHYCCDCFW(IntPtr handle, sbyte* order, uint length);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDCFWStatus(IntPtr handle, sbyte* status);

    [LibraryImport("qhyccd")]
    public static partial uint IsQHYCCDCFWPlugged(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDTrigerInterfaceNumber(IntPtr handle, uint* interfaceNumber);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDTrigerInterfaceName(IntPtr handle, uint interfaceIndex, sbyte* name);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerInterface(IntPtr handle, uint interfaceIndex);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDTrigerModeNumber(IntPtr handle, uint* modeNumber);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDTrigerModeName(IntPtr handle, uint modeIndex, sbyte* name);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerMode(IntPtr handle, uint modeIndex);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerFunction(IntPtr h, [MarshalAs(UnmanagedType.I1)] bool value);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerInOnly(IntPtr h, byte value);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerOutOnly(IntPtr h, byte value);

    [LibraryImport("qhyccd")]
    public static partial uint EnableQHYCCDTrigerOut(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint EnableQHYCCDTrigerOutA(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint SendSoftTriger2QHYCCDCam(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerFilterOnOff(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool onoff);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTrigerFilterTime(IntPtr handle, uint time);

    [LibraryImport("qhyccd")]
    public static partial void Bits16ToBits8(IntPtr h, byte* InputData16, byte* OutputData8, uint imageX, uint imageY, ushort B, ushort W);

    [LibraryImport("qhyccd")]
    public static partial void HistInfo192x130(IntPtr h, uint x, uint y, byte* InBuf, byte* OutBuf);

    [LibraryImport("qhyccd")]
    public static partial uint OSXInitQHYCCDFirmware([MarshalAs(UnmanagedType.LPStr)] string path);

    [LibraryImport("qhyccd")]
    public static partial uint OSXInitQHYCCDFirmwareArray();

    [LibraryImport("qhyccd")]
    public static partial uint OSXInitQHYCCDAndroidFirmwareArray(int idVendor, int idProduct, int fileDescriptor);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDChipInfo(IntPtr h, out double chipw, out double chiph, out uint imagew, out uint imageh, out double pixelw, out double pixelh, out uint bpp);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDEffectiveArea(IntPtr h, out uint startX, out uint startY, out uint sizeX, out uint sizeY);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDOverScanArea(IntPtr h, out uint startX, out uint startY, out uint sizeX, out uint sizeY);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDCurrentROI(IntPtr handle, out uint startX, out uint startY, out uint sizeX, out uint sizeY);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDImageStabilizationGravity(IntPtr handle, out int GravityX, out int GravityY);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDFocusSetting(IntPtr h, uint focusCenterX, uint focusCenterY);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDExposureRemaining(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDFWVersion(IntPtr h, [Out] byte[] buf);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDFPGAVersion(IntPtr h, byte fpga_index, [Out] byte[] buf);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDInterCamSerialParam(IntPtr h, uint opt);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDInterCamSerialTX(IntPtr h, sbyte* buf, uint length);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDInterCamSerialRX(IntPtr h, sbyte* buf);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDInterCamOledOnOff(IntPtr handle, byte onoff);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDInterCamOledBrightness(IntPtr handle, byte brightness);

    [LibraryImport("qhyccd")]
    public static partial uint SendFourLine2QHYCCDInterCamOled(IntPtr handle, sbyte* messagetemp, sbyte* messageinfo, sbyte* messagetime, sbyte* messagemode);

    [LibraryImport("qhyccd")]
    public static partial uint SendTwoLine2QHYCCDInterCamOled(IntPtr handle, sbyte* messageTop, sbyte* messageBottom);

    [LibraryImport("qhyccd")]
    public static partial uint SendOneLine2QHYCCDInterCamOled(IntPtr handle, sbyte* messageTop);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDCameraStatus(IntPtr h, byte* buf);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDShutterStatus(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint ControlQHYCCDShutter(IntPtr handle, byte status);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDPressure(IntPtr handle, out double pressure);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDHumidity(IntPtr handle, out double hd);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDI2CTwoWrite(IntPtr handle, ushort addr, ushort value);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDI2CTwoRead(IntPtr handle, ushort addr);

    [LibraryImport("qhyccd")]
    public static partial double GetQHYCCDReadingProgress(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint TestQHYCCDPIDParas(IntPtr h, double p, double i, double d);

    [LibraryImport("qhyccd")]
    public static partial uint DownloadFX3FirmWare(ushort vid, ushort pid, [MarshalAs(UnmanagedType.LPStr)] string imgpath);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDType(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDDebayerOnOff(IntPtr h, [MarshalAs(UnmanagedType.I1)] bool onoff);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDFineTone(IntPtr h, byte setshporshd, byte shdloc, byte shploc, byte shwidth);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDGPSVCOXFreq(IntPtr handle, ushort i);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDGPSLedCalMode(IntPtr handle, byte i);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDGPSLedCal(IntPtr handle, uint pos, byte width);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDGPSPOSA(IntPtr handle, byte is_slave, uint pos, byte width);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDGPSPOSB(IntPtr handle, byte is_slave, uint pos, byte width);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDGPSMasterSlave(IntPtr handle, byte i);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDGPSSlaveModeParameter(IntPtr handle, uint target_sec, uint target_us, uint deltaT_sec, uint deltaT_us, uint expTime);

    [LibraryImport("qhyccd")]
    public static partial void SetQHYCCDQuit();

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDVendRequestWrite(IntPtr h, byte req, ushort value, ushort index1, uint length, byte* data);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDVendRequestRead(IntPtr h, byte req, ushort value, ushort index1, uint length, byte* data);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDReadUSB_SYNC(IntPtr pDevHandle, byte endpoint, uint length, byte* data, uint timeout);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDLibusbBulkTransfer(IntPtr pDevHandle, byte endpoint, byte* data, uint length, int* transferred, uint timeout);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDSDKVersion(out uint year, out uint month, out uint day, out uint subday);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDPCIECardNum(uint* num);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDPCIECardVer(uint index, uint* year, uint* month, uint* day, uint* subday);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDNumberOfReadModes(IntPtr h, out uint numModes);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDReadModeNumberFromID(sbyte* id, uint* numModes);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDReadModeResolution(IntPtr h, uint modeNumber, uint* width, uint* height);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDReadModeName(IntPtr h, uint modeNumber, [Out] byte[] name);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDReadModeNameFromID(sbyte* id, uint modeNumber, sbyte* name);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDReadMode(IntPtr h, uint modeNumber);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDReadMode(IntPtr h, uint* modeNumber);

    // [LibraryImport("qhyccd")]
    // public static partial uint GetQHYCCDBeforeOpenParam(_QHYCamMinMaxStepValue* p, ControlId controlId);

    [LibraryImport("qhyccd")]
    public static partial uint EnableQHYCCDBurstMode(IntPtr h, [MarshalAs(UnmanagedType.I1)] bool i);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDBurstModeStartEnd(IntPtr h, uint start, uint end);

    [LibraryImport("qhyccd")]
    public static partial uint EnableQHYCCDBurstCountFun(IntPtr h, [MarshalAs(UnmanagedType.I1)] bool i);

    [LibraryImport("qhyccd")]
    public static partial uint ResetQHYCCDFrameCounter(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDBurstIDLE(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint ReleaseQHYCCDBurstIDLE(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint RereadQHYCCDBurstFrame(IntPtr h);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDBurstModePatchNumber(IntPtr h, uint value);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDEnableLiveModeAntiRBI(IntPtr h, uint value);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDWriteFPGA(IntPtr h, byte number, byte regindex, byte regvalue);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDWriteCMOS(IntPtr h, byte number, ushort regindex, ushort regvalue);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDTwoChannelCombineParameter(IntPtr handle, double x, double ah, double bh, double al, double bl);

    [LibraryImport("qhyccd")]
    public static partial uint EnableQHYCCDImageOSD(IntPtr h, uint i);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDPreciseExposureInfo(IntPtr h, uint* PixelPeriod_ps, uint* LinePeriod_ns, uint* FramePeriod_us, uint* ClocksPerLine, uint* LinesPerFrame, uint* ActualExposureTime, byte* isLongExposureMode);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDRollingShutterEndOffset(IntPtr h, uint row, double* offset);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDQuit();

    [LibraryImport("qhyccd")]
    public static partial ulong SetQHYCCDCallBack(delegate* unmanaged[Cdecl]<IntPtr, ulong, ulong, ulong, ulong> ProcCallBack, int Flag);

    [LibraryImport("qhyccd")]
    public static partial void RegisterPnpEventIn(delegate* unmanaged[Cdecl]<sbyte*, void> in_pnp_event_in_func);

    [LibraryImport("qhyccd")]
    public static partial void RegisterPnpEventOut(delegate* unmanaged[Cdecl]<sbyte*, void> in_pnp_event_out_func);

    [LibraryImport("qhyccd")]
    public static partial uint resetDev(sbyte* deviceID, uint readModeIndex, byte streamMode, IntPtr devHandle, uint* imageWidth, uint* imageHigh, uint bitDepth);

    [LibraryImport("qhyccd")]
    public static partial void RegisterDataEventSingle(delegate* unmanaged[Cdecl]<sbyte*, byte*, void> in_data_event_single_func);

    [LibraryImport("qhyccd")]
    public static partial void RegisterDataEventLive(delegate* unmanaged[Cdecl]<sbyte*, byte*, void> in_data_event_live_func);

    [LibraryImport("qhyccd")]
    public static partial void RegisterTransferEventError(delegate* unmanaged[Cdecl]<void> transfer_event_error_func);

    [LibraryImport("qhyccd")]
    public static partial void RegisterPnpEventUVLO(delegate* unmanaged[Cdecl]<sbyte*, byte, void> in_pnp_event_uvlo_func);

    [LibraryImport("qhyccd")]
    public static partial uint PCIEClearDDR(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint GetReadModesNumber(sbyte* deviceID, uint* numModes);

    [LibraryImport("qhyccd")]
    public static partial uint GetReadModeName(sbyte* deviceID, uint modeIndex, sbyte* modeName);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDSensorPhaseReTrain(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDReadInitConfigFlash(IntPtr handle, sbyte* configString_raw64);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDEraseInitConfigFlash(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDResetFlashULVOError(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDTestFlashULVOError(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDSetFlashInitPWM(IntPtr handle, byte pwm);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDGetDebugDataD3(IntPtr handle, sbyte* debugData_raw64);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDSolve(int timeout_s, float scale_l, float scale_h, float center_ra, float center_dec, float center_r, float* s_ra, float* s_dec, float* s_size_x, float* s_size_y, float* s_rotation);

    [LibraryImport("qhyccd", EntryPoint = "_Z23QHYCCDGetDebugControlID10CONTROL_IDbbd")]
    public static partial void QHYCCDGetDebugControlID(ControlId controlId, [MarshalAs(UnmanagedType.I1)] bool hasValue, [MarshalAs(UnmanagedType.I1)] bool isSetValue, double value);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDEqualizeHistogram(byte* pdata, int width, int height, int bpp);

    [LibraryImport("qhyccd")]
    public static partial int QHYCCD_fpga_list(IntPtr list);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_fpga_open(int id);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCD_fpga_close();

    [LibraryImport("qhyccd")]
    public static partial int QHYCCD_fpga_send(int chnl, IntPtr data, int len, int destoff, int last, ulong timeout);

    [LibraryImport("qhyccd")]
    public static partial int QHYCCD_fpga_recv(int chnl, IntPtr data, int len, ulong timeout);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCD_fpga_reset();

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDLoadCalibrationFrames(IntPtr handle, uint ImgW, uint ImgH, uint ImgBits, uint ImgChannel, sbyte* DarkFile, sbyte* FlatFile, sbyte* BiasFile);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDCalibrationOnOff(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool onoff);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDFrameDetectPos(IntPtr handle, uint pos);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDFrameDetectCode(IntPtr handle, byte code);

    [LibraryImport("qhyccd")]
    public static partial uint SetQHYCCDFrameDetectOnOff(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool onoff);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDSensorName(IntPtr handle, sbyte* name);

    [LibraryImport("qhyccd")]
    public static partial byte GetCameraIsSuperSpeedFromID(sbyte* id);

    [LibraryImport("qhyccd")]
    public static partial byte GetCameraStatusFromID(sbyte* id);

    [LibraryImport("qhyccd")]
    public static partial void EnableSupportOICamera(sbyte* password);

    [LibraryImport("qhyccd")]
    public static partial void QHYCCDResetEMMC(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool reset);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDReadEMMCState(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDReadEMMCAddress(IntPtr handle);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDReadEMMCFPGAData(IntPtr handle, uint* data);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDOpenEMMCMode(IntPtr handle, [MarshalAs(UnmanagedType.I1)] bool open);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDReadEMMC(IntPtr handle, uint address, uint length, byte* buffer);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCDWriteEMMC(IntPtr handle, uint address, uint length, byte* buffer);

    [LibraryImport("qhyccd")]
    public static partial uint RedirectCommand(IntPtr handle, sbyte* command, sbyte* response);

    [LibraryImport("qhyccd", EntryPoint = "_Z14call_pnp_eventv")]
    public static partial void call_pnp_event();

    [LibraryImport("qhyccd", EntryPoint = "_Z26call_pnp_event_device_uvloPch")]
    public static partial void call_pnp_event_device_uvlo(sbyte* id, byte status);

    [LibraryImport("qhyccd", EntryPoint = "_Z20call_data_event_livePcPh")]
    public static partial void call_data_event_live(sbyte* id, byte* imgdata);

    [LibraryImport("qhyccd", EntryPoint = "_Z25call_transfer_event_errorv")]
    public static partial void call_transfer_event_error();

    [LibraryImport("qhyccd", EntryPoint = "_Z25call_critical_event_errorPv")]
    public static partial void call_critical_event_error(IntPtr h);

    // [LibraryImport("qhyccd")]
    // public static partial void RegisterPnpEventIn(delegate* unmanaged[Cdecl]<sbyte*, void> in_pnp_event_in_func);

    // [LibraryImport("qhyccd")]
    // public static partial void RegisterPnpEventOut(delegate* unmanaged[Cdecl]<sbyte*, void> in_pnp_event_out_func);

    // [LibraryImport("qhyccd")]
    // public static partial void RegisterTransferEventError(delegate* unmanaged[Cdecl]<void> transfer_event_error_func);

    [LibraryImport("qhyccd")]
    public static partial void SetPCIECardInfo(IntPtr handle, byte index, byte value);

    [LibraryImport("qhyccd")]
    public static partial uint PCIEWriteCameraRegister1(IntPtr handle, byte idx, byte val);

    [LibraryImport("qhyccd")]
    public static partial uint PCIEWriteCameraRegister2(IntPtr handle, byte idx, byte val);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_DbGainToGainValue(IntPtr h, double dbgain, double* gainvalue);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_GainValueToDbGain(IntPtr h, double gainvalue, double* dbgain);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_curveSystemGain(IntPtr handle, double gainV, double* systemgain);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_curveFullWell(IntPtr handle, double gainV, double* fullwell);

    [LibraryImport("qhyccd")]
    public static partial uint QHYCCD_curveReadoutNoise(IntPtr handle, double gainV, double* readoutnoise);

    [LibraryImport("qhyccd")]
    public static partial uint GetQHYCCDFPGATemp(IntPtr handle, double* temp);

    [LibraryImport("qhyccd")]
    public static partial sbyte* GetQHYCCDLastError();

    [LibraryImport("qhyccd")]
    public static partial uint ClearQHYCCDImageQueue(IntPtr handle);
}

internal enum ControlId
{
    /*0*/
    CONTROL_BRIGHTNESS = 0, //!< image brightness
    /*1*/
    CONTROL_CONTRAST,       //!< image contrast
    /*2*/
    CONTROL_WBR,            //!< the red of white balance
    /*3*/
    CONTROL_WBB,            //!< the blue of white balance
    /*4*/
    CONTROL_WBG,            //!< the green of white balance
    /*5*/
    CONTROL_GAMMA,          //!< screen gamma
    /*6*/
    CONTROL_GAIN,           //!< camera gain
    /*7*/
    CONTROL_OFFSET,         //!< camera offset
    /*8*/
    CONTROL_EXPOSURE,       //!< expose time (us)
    /*9*/
    CONTROL_SPEED,          //!< transfer speed
    /*10*/
    CONTROL_TRANSFERBIT,    //!< image depth bits
    /*11*/
    CONTROL_CHANNELS,       //!< image channels
    /*12*/
    CONTROL_USBTRAFFIC,     //!< hblank
    /*13*/
    CONTROL_ROWNOISERE,     //!< row denoise
    /*14*/
    CONTROL_CURTEMP,        //!< current cmos or ccd temprature
    /*15*/
    CONTROL_CURPWM,         //!< current cool pwm
    /*16*/
    CONTROL_MANULPWM,       //!< set the cool pwm
    /*17*/
    CONTROL_CFWPORT,        //!< control camera color filter wheel port
    /*18*/
    CONTROL_COOLER,         //!< check if camera has cooler
    /*19*/
    CONTROL_ST4PORT,        //!< check if camera has st4port
    /*20*/
    CAM_COLOR,              /// FIXME!  CAM_IS_COLOR CAM_COLOR conflict
    /*21*/
    CAM_BIN1X1MODE,         //!< check if camera has bin1x1 mode
    /*22*/
    CAM_BIN2X2MODE,         //!< check if camera has bin2x2 mode
    /*23*/
    CAM_BIN3X3MODE,         //!< check if camera has bin3x3 mode
    /*24*/
    CAM_BIN4X4MODE,         //!< check if camera has bin4x4 mode
    /*25*/
    CAM_MECHANICALSHUTTER,                   //!< mechanical shutter
    /*26*/
    CAM_TRIGER_INTERFACE,                    //!< check if camera has triger interface
    /*27*/
    CAM_TECOVERPROTECT_INTERFACE,            //!< tec overprotect
    /*28*/
    CAM_SINGNALCLAMP_INTERFACE,              //!< singnal clamp
    /*29*/
    CAM_FINETONE_INTERFACE,                  //!< fine tone
    /*30*/
    CAM_SHUTTERMOTORHEATING_INTERFACE,       //!< shutter motor heating
    /*31*/
    CAM_CALIBRATEFPN_INTERFACE,              //!< calibrated frame
    /*32*/
    CAM_CHIPTEMPERATURESENSOR_INTERFACE,     //!< chip temperaure sensor
    /*33*/
    CAM_USBREADOUTSLOWEST_INTERFACE,         //!< usb readout slowest

    /*34*/
    CAM_8BITS,                               //!< 8bit depth
    /*35*/
    CAM_16BITS,                              //!< 16bit depth
    /*36*/
    CAM_GPS,                                 //!< check if camera has gps

    /*37*/
    CAM_IGNOREOVERSCAN_INTERFACE,            //!< ignore overscan area

    /*38*/  //QHYCCD_3A_AUTOBALANCE,					 //!< auto white balance//lyl move to 1024
    /*39*/
    QHYCCD_3A_AUTOEXPOSURE = 39,                     //!< auto exposure
    /*40*/
    QHYCCD_3A_AUTOFOCUS,
    /*41*/
    CONTROL_AMPV,                            //!< ccd or cmos ampv
    /*42*/
    CONTROL_VCAM,                            //!< Virtual Camera on off
    /*43*/
    CAM_VIEW_MODE,

    /*44*/
    CONTROL_CFWSLOTSNUM,         //!< check CFW slots number
    /*45*/
    IS_EXPOSING_DONE,
    /*46*/
    ScreenStretchB,
    /*47*/
    ScreenStretchW,
    /*48*/
    CONTROL_DDR,
    /*49*/
    CAM_LIGHT_PERFORMANCE_MODE,

    /*50*/
    CAM_QHY5II_GUIDE_MODE,
    /*51*/
    DDR_BUFFER_CAPACITY,
    /*52*/
    DDR_BUFFER_READ_THRESHOLD,
    /*53*/
    DefaultGain,
    /*54*/
    DefaultOffset,
    /*55*/
    OutputDataActualBits,
    /*56*/
    OutputDataAlignment,

    /*57*/
    CAM_SINGLEFRAMEMODE,
    /*58*/
    CAM_LIVEVIDEOMODE,
    /*59*/
    CAM_IS_COLOR,
    /*60*/
    hasHardwareFrameCounter,
    /*61*/
    CONTROL_MAX_ID_Error, //** No Use , last max index */
    /*62*/
    CAM_HUMIDITY,           //!<check if camera has	 humidity sensor  20191021 LYL Unified humidity function
    /*63*/
    CAM_PRESSURE,             //check if camera has pressure sensor
    /*64*/
    CONTROL_VACUUM_PUMP,        /// if camera has VACUUM PUMP
    /*65*/
    CONTROL_SensorChamberCycle_PUMP, ///air cycle pump for sensor drying
    /*66*/
    CAM_32BITS,
    /*67*/
    CAM_Sensor_ULVO_Status, /// Sensor working status [0:init  1:good  2:checkErr  3:monitorErr 8:good 9:powerChipErr]  410 461 411 600 268 [Eris board]
    /*68*/
    CAM_SensorPhaseReTrain, /// 2020,4040/PRO，6060,42PRO
    /*69*/
    CAM_InitConfigFromFlash, /// 2410 461 411 600 268 for now 268001 342 410 533 630 163
    /*70*/
    CAM_TRIGER_MODE, //check if camera has multiple triger mode
    /*71*/
    CAM_TRIGER_OUT, //check if camera support triger out function
    /*72*/
    CAM_BURST_MODE, //check if camera support burst mode
    /*73*/
    CAM_SPEAKER_LED_ALARM, // for OEM-600
    /*74*/
    CAM_WATCH_DOG_FPGA, // for _QHY5III178C Celestron, SDK have to feed this dog or it go reset

    /*75*/
    CAM_BIN6X6MODE,         //!< check if camera has bin6x6 mode
    /*76*/
    CAM_BIN8X8MODE,         //!< check if camera has bin8x8 mode
    /*77*/
    CAM_GlobalSensorGPSLED,         ///Show GPS LED tab on sharpCap
    /*78*/
    CONTROL_ImgProc,   /// Process image
    /*79*/
    CONTROL_RemoveRBI,   /// RBI, Remove single residual image
    /*80*/
    CONTROL_GlobalReset,        //!<image stabilization
    /*81*/
    CONTROL_FrameDetect,
    /*82*/
    CAM_GainDBConversion, //!<Supports the conversion between db and gain
    /*83*/
    CAM_CurveSystemGain,  //!
    /*84*/
    CAM_CurveFullWell,
    /*85*/
    CAM_CurveReadoutNoise,
    /*86*/
    CAM_UseAverageBinning,
    /*87*/
    CONTROL_OUTSIDE_PUMP_V2, // air pump outside

    /*88*/
    CONTROL_AUTOEXPOSURE,           //!<auto exposure
    /*89*/
    CONTROL_AUTOEXPTargetBrightness,    //!<auto exposure Target Brightness
    /*90*/
    CONTROL_AUTOEXPSampleArea,   //!<auto exposure Sample Area
    /*91*/
    CONTROL_AUTOEXPexpMaxMS,        //!<auto exposure max exp(ms)
    /*92*/
    CONTROL_AUTOEXPgainMax,         //!<auto exposure max gain
    /*93*/
    CONTROL_Error_Led,  // 992s 411s Error Led
    /*94*/
    CONTROL_HEATINGBOARD,         //!< control camera heating board
    /*95*/
    CONTROL_CAA_ROTATOR,          //!< CAA rotator angle (degrees, negative for reverse rotation)

    /* Do not Put Item after  CONTROL_MAX_ID !! This should be the max index of the list */
    /*Last One */
    CONTROL_MAX_ID,

    //TEST id name list
    /*1024*/
    CONTROL_AUTOWHITEBALANCE = 1024, //!<auto white balance  eg.CONTROL_TEST=1024
    ///*1025*/ CONTROL_AUTOEXPOSURE,			//!<auto exposure
    ///*1026*/ CONTROL_AUTOEXPTargetBrightness,//CONTROL_AUTOEXPmessureValue,
    ///*1027*/ CONTROL_AUTOEXPSampleArea,//CONTROL_AUTOEXPmessureMethod,
    ///*1028*/ CONTROL_AUTOEXPexpMaxMS,       //!<auto exposure max exp(ms)
    ///*1029*/ CONTROL_AUTOEXPgainMax,        //!<auto exposure max gain
    /*1030*/
    CONTROL_ImageStabilization,    //!<image stabilization      
    /*1031*/
    CONTROL_GAINdB,                //!<uesed to test dBGain control  //CONTROL_dB_TO_GAIN
    /*1032*/
    CONTROL_DPC,                   //!<Turn on or off the image DPC function(Remove thermal noise)
    /*1033*/
    CONTROL_DPC_value,             //!<value the image DPC function(Remove thermal noise)
    /*1034*/
    CONTROL_HDR,                   //!<HDR For cameras with high gain and low gain channels combined into 16 bits, set combination parameters>
                                   //!<HDR status  0:As-is output  1:Splice according to k and b values  2:Calculate k and b, only once
    /*1035*/ //CONTROL_HDR_H_k,               //!<HDR H k
    /*1036*/ //CONTROL_HDR_H_b,               //!<HDR H b
    /*1035*/
    CONTROL_HDR_L_k,               //!<HDR L k
    /*1036*/
    CONTROL_HDR_L_b,              //!<HDR L b
    /*1037*/
    CONTROL_HDR_x,//,                //!<HDR X
    /*1038*/
    CONTROL_HDR_showKB            //!show HDR kb
                                  //CONTROL_SHOWIMG
};
