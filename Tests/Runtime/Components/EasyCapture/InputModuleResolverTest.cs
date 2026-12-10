// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

// Test-basis: docs/design/Design/EasyCapture_ja.md

using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using Ukai.TestDoubles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using Object = UnityEngine.Object;

namespace Ukai.Components.EasyCapture
{
    [TestFixture]
    [Timeout(10000)] // The helpers that wait for EventSystem.Update to assign the module have no time limit
    public class InputModuleResolverTest
    {
        public enum NullCause
        {
            EventSystemIsNull,
            CurrentInputModuleIsNull,
        }

        public enum PreviousCall
        {
            None,
            Null,
            InputSystemUIInputModule,
            OtherModule,
            TheSameOtherModule,
        }

        public enum FirstCall
        {
            InputSystemUIInputModule,
            EventSystemIsNull,
            CurrentInputModuleIsNull,
        }

        public enum ObtainedModule
        {
            InputSystemUIInputModule,
            OtherModule,
        }

        private ILogHandler _originalLogHandler = null!;
        private SpyLogHandler _spyLogHandler = null!;
        private InputSettings _originalInputSettings = null!;
        private InputSettings? _temporaryInputSettings;

        [SetUp]
        public void SetUp()
        {
            _originalLogHandler = Debug.unityLogger.logHandler;
            _spyLogHandler = new SpyLogHandler();
            Debug.unityLogger.logHandler = _spyLogHandler;
            _originalInputSettings = InputSystem.settings;
        }

        [TearDown]
        public void TearDown()
        {
            Debug.unityLogger.logHandler = _originalLogHandler;
            InputSystem.settings = _originalInputSettings;
            if (_temporaryInputSettings != null)
            {
                Object.Destroy(_temporaryInputSettings);
                _temporaryInputSettings = null;
            }
        }

        private int ErrorCount => _spyLogHandler.Logs.Count(x => x.LogType == LogType.Error);

        private void SetUpdateMode(InputSettings.UpdateMode updateMode)
        {
            _temporaryInputSettings = ScriptableObject.CreateInstance<InputSettings>();
            _temporaryInputSettings.updateMode = updateMode;
            InputSystem.settings = _temporaryInputSettings;
        }

        private static async Task<EventSystem> CreateEventSystemAsync(Type moduleType)
        {
            var gameObject = new GameObject();
            var eventSystem = gameObject.AddComponent<EventSystem>();
            gameObject.AddComponent(moduleType);
            EventSystem.current = eventSystem;
            while (eventSystem.currentInputModule == null) // EventSystem.Update assigns the module
            {
                await Awaitable.NextFrameAsync();
            }

            return eventSystem;
        }

        private static Task<EventSystem> CreateEventSystemWithInputSystemUIInputModuleAsync() =>
            CreateEventSystemAsync(typeof(InputSystemUIInputModule));

        private static Task<EventSystem> CreateEventSystemWithOtherModuleAsync() =>
            CreateEventSystemAsync(typeof(DummyInputModule));

        private static Task<EventSystem> CreateEventSystemAsync(ObtainedModule obtainedModule) =>
            obtainedModule switch
            {
                ObtainedModule.InputSystemUIInputModule => CreateEventSystemWithInputSystemUIInputModuleAsync(),
                _ => CreateEventSystemWithOtherModuleAsync(),
            };

        private static EventSystem? CreateNull(NullCause nullCause) => nullCause switch
        {
            NullCause.EventSystemIsNull => null,
            _ => new GameObject().AddComponent<EventSystem>(),
        };

        private static void CallWithNull(InputModuleResolver sut, NullCause nullCause, int count)
        {
            var eventSystem = CreateNull(nullCause);
            for (var i = 0; i < count; i++)
            {
                sut.TryGetModule(eventSystem, out _);
            }
        }

        private static async Task CallPreviouslyAsync(InputModuleResolver sut, PreviousCall previousCall,
            EventSystem? eventSystemUnderTest)
        {
            switch (previousCall)
            {
                case PreviousCall.None:
                    break;
                case PreviousCall.Null:
                    CallWithNull(sut, NullCause.EventSystemIsNull, 1);
                    break;
                case PreviousCall.InputSystemUIInputModule:
                    sut.TryGetModule(await CreateEventSystemWithInputSystemUIInputModuleAsync(), out _);
                    break;
                case PreviousCall.OtherModule:
                    sut.TryGetModule(await CreateEventSystemWithOtherModuleAsync(), out _);
                    break;
                case PreviousCall.TheSameOtherModule:
                    sut.TryGetModule(eventSystemUnderTest, out _);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(previousCall), previousCall, null);
            }
        }

        private static async Task<EventSystem?> CreateFirstCallEventSystemAsync(FirstCall firstCall) =>
            firstCall switch
            {
                FirstCall.InputSystemUIInputModule => await CreateEventSystemWithInputSystemUIInputModuleAsync(),
                FirstCall.EventSystemIsNull => CreateNull(NullCause.EventSystemIsNull),
                _ => CreateNull(NullCause.CurrentInputModuleIsNull),
            };

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_NothingRememberedAndOtherModule_LogsError()
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleRememberedAndSameModule_DoesNotLogError()
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();
            sut.TryGetModule(eventSystem, out _);
            _spyLogHandler.Logs.Clear();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(0));
        }

        [TestCase(typeof(DummyInputModule))]
        [TestCase(typeof(AnotherDummyInputModule))]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleRememberedAndDifferentModule_LogsError(Type differentModule)
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var differentEventSystem = await CreateEventSystemAsync(differentModule);
            var sut = new InputModuleResolver();
            sut.TryGetModule(eventSystem, out _);
            _spyLogHandler.Logs.Clear();

            sut.TryGetModule(differentEventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleRememberedAndInputSystemUIInputModuleThenSameModule_LogsError()
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var inputSystemEventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();
            sut.TryGetModule(eventSystem, out _);
            sut.TryGetModule(inputSystemEventSystem, out _);
            _spyLogHandler.Logs.Clear();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleRememberedAndNullThenSameModule_LogsError(
            [Values] NullCause nullCause)
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();
            sut.TryGetModule(eventSystem, out _);
            CallWithNull(sut, nullCause, 1);
            _spyLogHandler.Logs.Clear();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_NothingRememberedAndInputSystemUIInputModuleOrNullThenOtherModule_LogsError(
            [Values] FirstCall firstCall)
        {
            var firstEventSystem = await CreateFirstCallEventSystemAsync(firstCall);
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();
            sut.TryGetModule(firstEventSystem, out _);
            _spyLogHandler.Logs.Clear();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleARememberedAndModuleBThenModuleA_LogsError()
        {
            var eventSystemA = await CreateEventSystemWithOtherModuleAsync();
            var eventSystemB = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystemA, out _);
            sut.TryGetModule(eventSystemB, out _);
            sut.TryGetModule(eventSystemA, out _);

            Assert.That(ErrorCount, Is.EqualTo(3));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleObtainedAfter299Nulls_DoesNotLogNullErrorWithin299MoreNulls(
            [Values] ObtainedModule obtainedModule)
        {
            var eventSystem = await CreateEventSystemAsync(obtainedModule);
            var sut = new InputModuleResolver();
            CallWithNull(sut, NullCause.EventSystemIsNull, 299);
            sut.TryGetModule(eventSystem, out _);
            _spyLogHandler.Logs.Clear();

            CallWithNull(sut, NullCause.EventSystemIsNull, 299);

            Assert.That(ErrorCount, Is.EqualTo(0));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleObtainedAfter299Nulls_LogsNullErrorAt300thNullAfterIt(
            [Values] ObtainedModule obtainedModule)
        {
            var eventSystem = await CreateEventSystemAsync(obtainedModule);
            var sut = new InputModuleResolver();
            CallWithNull(sut, NullCause.EventSystemIsNull, 299);
            sut.TryGetModule(eventSystem, out _);
            CallWithNull(sut, NullCause.EventSystemIsNull, 299);
            _spyLogHandler.Logs.Clear();

            CallWithNull(sut, NullCause.EventSystemIsNull, 1);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_ModuleObtainedAfterNullErrorLogged_LogsNullErrorAgainAt300Nulls()
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();

            CallWithNull(sut, NullCause.EventSystemIsNull, 300);
            sut.TryGetModule(eventSystem, out _);
            CallWithNull(sut, NullCause.EventSystemIsNull, 300);

            Assert.That(ErrorCount, Is.EqualTo(2));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void CheckEnvironment_UpdateModeIsDynamicUpdate_DoesNotLogWarning()
        {
            SetUpdateMode(InputSettings.UpdateMode.ProcessEventsInDynamicUpdate);
            var context = new GameObject();

            InputModuleResolver.CheckEnvironment(context);

            Assert.That(_spyLogHandler.Logs.Select(x => x.LogType), Has.No.Member(LogType.Warning));
        }

        [TestCase(InputSettings.UpdateMode.ProcessEventsInFixedUpdate)]
        [TestCase(InputSettings.UpdateMode.ProcessEventsManually)]
        [CreateScene(unloadOthers: true)]
        public void CheckEnvironment_UpdateModeIsNotDynamicUpdate_LogsWarningWithContext(
            InputSettings.UpdateMode updateMode)
        {
            SetUpdateMode(updateMode);
            var context = new GameObject();

            InputModuleResolver.CheckEnvironment(context);

            var actual = _spyLogHandler.Logs.Where(x => x.LogType == LogType.Warning).Select(x => x.Context);
            Assert.That(actual, Is.EqualTo(new Object[] { context }));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_InputSystemUIInputModule_ReturnsTrue()
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();

            var actual = sut.TryGetModule(eventSystem, out _);

            Assert.That(actual, Is.True);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_InputSystemUIInputModule_OutputsTheModule()
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystem, out var actual);

            Assert.That(actual, Is.SameAs(eventSystem.currentInputModule));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_InputSystemUIInputModule_DoesNotLogError()
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystem, out _);

            Assert.That(ErrorCount, Is.EqualTo(0));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_OtherModule_ReturnsFalse()
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();

            var actual = sut.TryGetModule(eventSystem, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_OtherModule_OutputsNull()
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystem, out var actual);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_EventSystemOrCurrentInputModuleIsNull_ReturnsFalse([Values] NullCause nullCause)
        {
            var eventSystem = CreateNull(nullCause);
            var sut = new InputModuleResolver();

            var actual = sut.TryGetModule(eventSystem, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_EventSystemOrCurrentInputModuleIsNull_OutputsNull([Values] NullCause nullCause)
        {
            var eventSystem = CreateNull(nullCause);
            var sut = new InputModuleResolver();

            sut.TryGetModule(eventSystem, out var actual);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_NullFewerThan300TimesInARow_DoesNotLogError(
            [Values(1, 150, 299)] int nullCount,
            [Values] NullCause nullCause)
        {
            var sut = new InputModuleResolver();

            CallWithNull(sut, nullCause, nullCount);

            Assert.That(ErrorCount, Is.EqualTo(0));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_Null300TimesInARow_LogsError([Values] NullCause nullCause)
        {
            var sut = new InputModuleResolver();
            CallWithNull(sut, nullCause, 299);
            _spyLogHandler.Logs.Clear();

            CallWithNull(sut, nullCause, 1);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_EventSystemIsNull300TimesInARowWhileDisabledEventSystemExists_DoesNotLogError()
        {
            new GameObject().AddComponent<EventSystem>().enabled = false;
            var sut = new InputModuleResolver();

            CallWithNull(sut, NullCause.EventSystemIsNull, 300);

            Assert.That(ErrorCount, Is.EqualTo(0));
        }

        [TestCase(301)]
        [TestCase(601)]
        [CreateScene(unloadOthers: true)]
        public void TryGetModule_NullMoreThan300TimesInARow_LogsErrorOnlyOnce(int nullCount)
        {
            var sut = new InputModuleResolver();

            CallWithNull(sut, NullCause.EventSystemIsNull, nullCount);

            Assert.That(ErrorCount, Is.EqualTo(1));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_InputSystemUIInputModule_InputsOtherThanModuleTypeDoNotAffectReturnValue(
            [Values(PreviousCall.None, PreviousCall.Null, PreviousCall.OtherModule)]
            PreviousCall previousCall)
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, eventSystem);

            var actual = sut.TryGetModule(eventSystem, out _);

            Assert.That(actual, Is.True);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_InputSystemUIInputModule_InputsOtherThanModuleTypeDoNotAffectOutputModule(
            [Values(PreviousCall.None, PreviousCall.Null, PreviousCall.OtherModule)]
            PreviousCall previousCall)
        {
            var eventSystem = await CreateEventSystemWithInputSystemUIInputModuleAsync();
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, eventSystem);

            sut.TryGetModule(eventSystem, out var actual);

            Assert.That(actual, Is.SameAs(eventSystem.currentInputModule));
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_OtherModule_InputsOtherThanModuleTypeDoNotAffectReturnValue(
            [Values(PreviousCall.None, PreviousCall.Null, PreviousCall.InputSystemUIInputModule,
                PreviousCall.TheSameOtherModule)]
            PreviousCall previousCall)
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, eventSystem);

            var actual = sut.TryGetModule(eventSystem, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_OtherModule_InputsOtherThanModuleTypeDoNotAffectOutputModule(
            [Values(PreviousCall.None, PreviousCall.Null, PreviousCall.InputSystemUIInputModule,
                PreviousCall.TheSameOtherModule)]
            PreviousCall previousCall)
        {
            var eventSystem = await CreateEventSystemWithOtherModuleAsync();
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, eventSystem);

            sut.TryGetModule(eventSystem, out var actual);

            Assert.That(actual, Is.Null);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task TryGetModule_EventSystemOrCurrentInputModuleIsNull_InputsOtherThanNullDoNotAffectReturnValue(
            [Values(PreviousCall.None, PreviousCall.InputSystemUIInputModule, PreviousCall.OtherModule)]
            PreviousCall previousCall,
            [Values(0, 300)] int consecutiveNullsBefore)
        {
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, null);
            CallWithNull(sut, NullCause.EventSystemIsNull, consecutiveNullsBefore);

            var actual = sut.TryGetModule(null, out _);

            Assert.That(actual, Is.False);
        }

        [Test]
        [CreateScene(unloadOthers: true)]
        public async Task
            TryGetModule_EventSystemOrCurrentInputModuleIsNull_InputsOtherThanNullDoNotAffectOutputModule(
                [Values(PreviousCall.None, PreviousCall.InputSystemUIInputModule, PreviousCall.OtherModule)]
                PreviousCall previousCall,
                [Values(0, 300)] int consecutiveNullsBefore)
        {
            var sut = new InputModuleResolver();
            await CallPreviouslyAsync(sut, previousCall, null);
            CallWithNull(sut, NullCause.EventSystemIsNull, consecutiveNullsBefore);

            sut.TryGetModule(null, out var actual);

            Assert.That(actual, Is.Null);
        }
    }
}
