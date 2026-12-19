using GrinVideoEncoder.Models;
using GrinVideoEncoder.Services;
using GrinVideoEncoder.Utils;

namespace Tests;

public class VideoProcessorServiceTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GetVaapiOutputParameters_UsesEncoderAndQuality(bool tenBit)
	{
		string[] parameters = VideoEncoder.GetVaapiOutputParameters(28, tenBit);

		Assert.Contains("-c:v hevc_vaapi", parameters);
		Assert.Contains("-global_quality 28", parameters);
	}

	[Theory]
	[InlineData(false, "-vf format=nv12,hwupload")]
	[InlineData(true, "-vf format=p010,hwupload")]
	public void GetVaapiOutputParameters_UploadsPixelFormatOfBitDepth(bool tenBit, string expected)
	{
		string[] parameters = VideoEncoder.GetVaapiOutputParameters(28, tenBit);

		Assert.Contains(expected, parameters);
		Assert.Single(parameters, parameter => parameter.StartsWith("-vf"));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GetVaapiOutputParameters_NeverTagsHvc1_BecauseItCorruptsTheVideo(bool tenBit)
	{
		Assert.DoesNotContain(VideoEncoder.GetVaapiOutputParameters(28, tenBit), parameter => parameter.Contains("hvc1"));
	}

	[Theory]
	[InlineData(VideoFile.BIT_DEPTH_UNKNOWN, true, 8)]
	[InlineData(8, true, 8)]
	[InlineData(10, true, 10)]
	[InlineData(12, true, 10)]
	[InlineData(10, false, 8)]
	[InlineData(12, false, 8)]
	public void GetVaapiOutputBitDepth_KeepsTenBitOnlyForHighBitDepthWithMain10(int sourceBitDepth, bool supportsMain10, int expected)
	{
		Assert.Equal(expected, VideoEncoder.GetVaapiOutputBitDepth(sourceBitDepth, supportsMain10));
	}

	[Fact]
	public void HasOutputFile_MissingFile_ReturnsFalse()
	{
		Assert.False(VideoEncoder.HasOutputFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mp4")));
	}

	[Theory]
	[InlineData(0, false)]
	[InlineData(1, true)]
	public void HasOutputFile_ExistingFile_RequiresContent(int size, bool expected)
	{
		string filePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".mp4");
		File.WriteAllBytes(filePath, new byte[size]);
		try
		{
			Assert.Equal(expected, VideoEncoder.HasOutputFile(filePath));
		}
		finally
		{
			File.Delete(filePath);
		}
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_ValidTimeString_ReturnsParsedTimeSpan()
	{
		string log = "frame=  123 fps= 30 q=28.0 size=   1024kB time=00:01:30.50 bitrate= 2000kbps";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(0, result.Value.Hours);
		Assert.Equal(1, result.Value.Minutes);
		Assert.Equal(30, result.Value.Seconds);
		Assert.Equal(500, result.Value.Milliseconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_HoursMinutesSeconds_ReturnsParsedTimeSpan()
	{
		string log = "frame= 5000 fps= 60 q=25.0 size=  50000kB time=02:15:45.00 bitrate= 5000kbps";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(2, result.Value.Hours);
		Assert.Equal(15, result.Value.Minutes);
		Assert.Equal(45, result.Value.Seconds);
		Assert.Equal(0, result.Value.Milliseconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_ZeroTime_ReturnsZeroTimeSpan()
	{
		string log = "time=00:00:00.00";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(TimeSpan.Zero, result.Value);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_NullInput_ReturnsNull()
	{
		var result = VideoEncoder.ParseFfmpegToTimeSpan(null);

		Assert.Null(result);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_EmptyString_ReturnsNull()
	{
		var result = VideoEncoder.ParseFfmpegToTimeSpan("");

		Assert.Null(result);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_NoTimeInString_ReturnsNull()
	{
		string log = "frame=  123 fps= 30 q=28.0 size=   1024kB bitrate= 2000kbps";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.Null(result);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_InvalidFormat_ReturnsNull()
	{
		string log = "time=invalid";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.Null(result);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_FractionalSeconds_HandlesCorrectly()
	{
		string log = "time=00:00:10.75";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(0, result.Value.Hours);
		Assert.Equal(0, result.Value.Minutes);
		Assert.Equal(10, result.Value.Seconds);
		Assert.Equal(750, result.Value.Milliseconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_TypicalProgressLine_Parses()
	{
		string log = "frame= 1000 fps=120 q=23.0 Lsize=   25600kB time=00:05:33.24 bitrate= 630.2kbits/s speed=4.01x";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(0, result.Value.Hours);
		Assert.Equal(5, result.Value.Minutes);
		Assert.Equal(33, result.Value.Seconds);
		Assert.Equal(240, result.Value.Milliseconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_LongDuration_Parses()
	{
		string log = "time=99:59:59.99";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(99, (int)result.Value.TotalHours);
		Assert.Equal(59, result.Value.Minutes);
		Assert.Equal(59, result.Value.Seconds);
		Assert.Equal(990, result.Value.Milliseconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_TotalSeconds_IsAccurate()
	{
		string log = "time=01:30:00.00";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(5400.0, result.Value.TotalSeconds);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_MultipleTimeOccurrences_ParsesFirst()
	{
		string log = "time=00:01:00.00 time=00:02:00.00";

		var result = VideoEncoder.ParseFfmpegToTimeSpan(log);

		Assert.NotNull(result);
		Assert.Equal(1, result.Value.Minutes);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_WhitespaceOnly_ReturnsNull()
	{
		var result = VideoEncoder.ParseFfmpegToTimeSpan("   ");

		Assert.Null(result);
	}

	[Fact]
	public void ParseFfmpegToTimeSpan_PartialTimeFormat_ReturnsNull()
	{
		var result = VideoEncoder.ParseFfmpegToTimeSpan("time=00:01");

		Assert.Null(result);
	}

	[Fact]
	public void DescribeFailure_NonZeroExit_GivesCodeAndLastLines()
	{
		string[] lines = ["Subtitle encoding currently only possible from text to text or bitmap to bitmap", "Error opening output files: Invalid argument"];

		Assert.Equal(
			"FFmpeg exited with code 234: Subtitle encoding currently only possible from text to text or bitmap to bitmap | Error opening output files: Invalid argument",
			VideoEncoder.DescribeFailure(234, lines, string.Empty, string.Empty));
	}

	[Fact]
	public void DescribeFailure_StartError_GivesIt()
	{
		Assert.Equal("FFmpeg could not start: No such file or directory", VideoEncoder.DescribeFailure(-1, [], "No such file or directory", string.Empty));
	}

	[Fact]
	public void DescribeFailure_WithFailReason_AppendsIt()
	{
		Assert.Equal("FFmpeg exited with code 1: boom - too many errors", VideoEncoder.DescribeFailure(1, ["boom"], string.Empty, "too many errors"));
	}

	[Fact]
	public void ComputeFpsRange_ConstantFrameRate_ReturnsSameMinAndMax()
	{
		(double min, double max) = VideoProcessorService.ComputeFpsRange("0.000000\n0.040000\n0.080000\n0.120000\n");

		Assert.Equal(25, min, 3);
		Assert.Equal(25, max, 3);
	}

	[Fact]
	public void ComputeFpsRange_VariableFrameRate_ReturnsRange()
	{
		// 25 FPS then 50 FPS, with ffprobe's trailing commas and an N/A line
		(double min, double max) = VideoProcessorService.ComputeFpsRange("0.000000,\n0.040000,\nN/A\n0.080000,\n0.100000,\n");

		Assert.Equal(25, min, 3);
		Assert.Equal(50, max, 3);
	}

	[Theory]
	[InlineData("")]
	[InlineData("0.000000\n")]
	[InlineData("1.0\n1.0\n")]
	public void ComputeFpsRange_NotEnoughFrames_ReturnsZero(string output)
	{
		Assert.Equal((0.0, 0.0), VideoProcessorService.ComputeFpsRange(output));
	}
}