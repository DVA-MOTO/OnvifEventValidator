using System;
using System.Collections.Generic;
using OnvifEventValidator.Core.Services;
using Xunit;

namespace OnvifEventValidator.Tests.Services
{
    public sealed class XmlEventParserTests
    {
        private readonly XmlEventParser _parser = new();

        [Fact]
        public void ParseNotificationMessage_WithMultipleSimpleItems_ExtractsAllPairsAndMarksUnityNative()
        {
            string nowUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            string xml = $@"
                <wsnt:NotificationMessage xmlns:wsnt=""http://docs.oasis-open.org/wsn/b-2""
                                          xmlns:tns1=""http://www.onvif.org/ver10/topics""
                                          xmlns:tt=""http://www.onvif.org/ver10/schema"">
                    <wsnt:Topic Dialect=""http://www.onvif.org/ver10/tev/topicExpression/ConcreteSet"">
                        tns1:RuleEngine/CellMotionDetector/Motion
                    </wsnt:Topic>
                    <wsnt:Message>
                        <tt:Message UtcTime=""{nowUtc}"" PropertyOperation=""Changed"">
                            <tt:Source>
                                <tt:SimpleItem Name=""VideoSourceConfigurationToken"" Value=""VideoSourceToken_1"" />
                                <tt:SimpleItem Name=""Rule"" Value=""MyMotionDetectorRule"" />
                            </tt:Source>
                            <tt:Data>
                                <tt:SimpleItem Name=""IsMotion"" Value=""true"" />
                                <tt:SimpleItem Name=""Confidence"" Value=""98"" />
                            </tt:Data>
                        </tt:Message>
                    </wsnt:Message>
                </wsnt:NotificationMessage>";

            var advertised = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "RuleEngine/CellMotionDetector/Motion"
            };

            var result = _parser.ParseNotificationMessage(xml, advertised);

            Assert.NotNull(result);
            Assert.Equal("Changed", result.PropertyOperation);
            Assert.Equal(2, result.SourceItems.Count);
            Assert.Equal("VideoSourceToken_1", result.SourceItems["VideoSourceConfigurationToken"]);
            Assert.Equal("MyMotionDetectorRule", result.SourceItems["Rule"]);
            Assert.Equal(2, result.DataItems.Count);
            Assert.Equal("true", result.DataItems["IsMotion"]);
            Assert.Equal("98", result.DataItems["Confidence"]);
            Assert.Equal("Unity Native", result.UnityCompatibility);
        }

        [Fact]
        public void ParseNotificationMessage_WithFactoryResetYear2000Clock_FlagsCriticalClockDriftWarning()
        {
            string xml = @"
                <wsnt:NotificationMessage xmlns:wsnt=""http://docs.oasis-open.org/wsn/b-2""
                                          xmlns:tns1=""http://www.onvif.org/ver10/topics""
                                          xmlns:tt=""http://www.onvif.org/ver10/schema"">
                    <wsnt:Topic>tns1:VideoSource/MotionAlarm</wsnt:Topic>
                    <wsnt:Message>
                        <tt:Message UtcTime=""2000-01-05T16:56:54Z"" PropertyOperation=""Initialized"">
                            <tt:Source>
                                <tt:SimpleItem Name=""Source"" Value=""000"" />
                            </tt:Source>
                            <tt:Data>
                                <tt:SimpleItem Name=""State"" Value=""false"" />
                            </tt:Data>
                        </tt:Message>
                    </wsnt:Message>
                </wsnt:NotificationMessage>";

            var result = _parser.ParseNotificationMessage(xml);

            Assert.NotNull(result);
            Assert.Equal("Warning", result.UnityCompatibility);
            Assert.Contains("CRITICAL CLOCK DRIFT", result.ConformanceNotes);
        }

        [Fact]
        public void ParseNotificationMessage_WithUnadvertisedVendorTopicAndMissingOperation_FlagsWarning()
        {
            string nowUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            string xml = $@"
                <wsnt:NotificationMessage xmlns:wsnt=""http://docs.oasis-open.org/wsn/b-2""
                                          xmlns:tt=""http://www.onvif.org/ver10/schema"">
                    <wsnt:Topic>tnsVendor:CustomAnalytics/Loitering</wsnt:Topic>
                    <wsnt:Message>
                        <tt:Message UtcTime=""{nowUtc}"">
                            <tt:Source>
                                <tt:SimpleItem Name=""Channel"" Value=""1"" />
                            </tt:Source>
                            <tt:Data />
                        </tt:Message>
                    </wsnt:Message>
                </wsnt:NotificationMessage>";

            var advertised = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "VideoSource/MotionAlarm"
            };

            var result = _parser.ParseNotificationMessage(xml, advertised);

            Assert.NotNull(result);
            Assert.Equal("Stateless", result.PropertyOperation);
            Assert.Equal("Warning", result.UnityCompatibility);
            Assert.Contains("Vendor-specific namespace", result.ConformanceNotes);
            Assert.Contains("not declared in camera GetEventProperties", result.ConformanceNotes);
            Assert.Contains("Missing PropertyOperation", result.ConformanceNotes);
        }
    
        [Fact]
        public void ParseNotificationMessage_InitializedEventWithOldLastStateChangeOnSyncedCamera_MarksUnityNative()
        {
            string twoHoursAgoUtc = DateTime.UtcNow.AddHours(-2).ToString("yyyy-MM-ddTHH:mm:ssZ");
            string xml = $@"
                <wsnt:NotificationMessage xmlns:wsnt=""http://docs.oasis-open.org/wsn/b-2""
                                          xmlns:tns1=""http://www.onvif.org/ver10/topics""
                                          xmlns:tt=""http://www.onvif.org/ver10/schema"">
                    <wsnt:Topic>tns1:VideoSource/MotionAlarm</wsnt:Topic>
                    <wsnt:Message>
                        <tt:Message UtcTime=""{twoHoursAgoUtc}"" PropertyOperation=""Initialized"">
                            <tt:Source><tt:SimpleItem Name=""Source"" Value=""VideoSource_1"" /></tt:Source>
                            <tt:Data><tt:SimpleItem Name=""State"" Value=""false"" /></tt:Data>
                        </tt:Message>
                    </wsnt:Message>
                </wsnt:NotificationMessage>";

            var advertised = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "VideoSource/MotionAlarm" };
            var result = _parser.ParseNotificationMessage(xml, advertised, TimeSpan.FromSeconds(1));

            Assert.NotNull(result);
            Assert.Equal("Unity Native", result.UnityCompatibility);
        }
    }
}
