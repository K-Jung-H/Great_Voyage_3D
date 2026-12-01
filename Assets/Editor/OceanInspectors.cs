using GreatVoyage.Ocean;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GreatVoyage.Editor
{
    internal static class OceanInspectorUI
    {
        internal static void Header(VisualElement root,string text)
        {
            var label=new Label(text);
            label.style.unityFontStyleAndWeight=FontStyle.Bold;
            label.style.marginTop=8;
            root.Add(label);
        }

        internal static void Field(VisualElement root,SerializedObject data,string name,string label)
            => root.Add(new PropertyField(data.FindProperty(name),label));

        internal static void Select(VisualElement root,Object value,string label)
        {
            var button=new Button(()=>
            {
                if(!value) return;
                Selection.activeObject=value;
                EditorGUIUtility.PingObject(value);
            }) { text=label };
            button.SetEnabled(value);
            root.Add(button);
        }
    }

    [CustomEditor(typeof(DwtOceanRegion))]
    public sealed class DwtOceanRegionEditor : UnityEditor.Editor
    {
        public bool HasFrameBounds() => true;
        public Bounds OnGetFrameBounds() => ((DwtOceanRegion)target).DisplayBounds;
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            var region=(DwtOceanRegion)target;
            OceanInspectorUI.Header(root,"공통 수면 데이터");
            OceanInspectorUI.Field(root,serializedObject,"waveField","Wave Field");
            var shared=new VisualElement();
            root.Add(shared);
            DwtWaveField displayedField=null;
            DwtOceanQualityProfile displayedProfile=null;
            Material displayedMaterial=null;
            bool initialized=false;
            void RefreshShared()
            {
                if(!region) return;
                var field=region.WaveField;
                var profile=region.QualityProfile;
                var material=field ? field.WaveMaterial : null;
                if(initialized && field==displayedField && profile==displayedProfile && material==displayedMaterial) return;
                initialized=true; displayedField=field; displayedProfile=profile;
                displayedMaterial=material;
                shared.Clear();
                OceanInspectorUI.Select(shared,field,"공통 수면 데이터 열기");
                OceanInspectorUI.Select(shared,material,"실제 수면 Material 열기 (높이·색상)");
                if(material)
                {
                    shared.Add(new HelpBox("높이·색상 등 수면 외관은 이 공통 Material에서 편집합니다. 아래 렌더링 템플릿의 값은 외관 설정에 사용하지 않습니다.",HelpBoxMessageType.Info));
                    var appearance=new Foldout { text="실제 수면 Material 속성",value=false };
                    appearance.Add(new InspectorElement(material)); shared.Add(appearance);
                }
                if(profile)
                {
                    shared.Add(new HelpBox("이 바다의 형상·픽셀 품질은 공통 프로필에서 조절합니다. 연결된 다른 Ocean에도 함께 적용됩니다.",HelpBoxMessageType.Info));
                    OceanInspectorUI.Select(shared,profile,"공통 품질 프로필 열기");
                    var foldout=new Foldout { text="공통 품질 설정",value=false };
                    foldout.Add(new InspectorElement(profile));
                    shared.Add(foldout);
                }
                else
                {
                    shared.Add(new HelpBox("공통 프로필이 없어 호환용 지역 품질 설정을 사용합니다.",HelpBoxMessageType.Warning));
                    var legacy=new Foldout { text="호환 품질 설정",value=false };
                    string[] names={"useTessellation","nearDistance","farDistance","fineSpacing","coarseSpacing","maxTessellation",
                        "usePixelLod","detailFadeStart","detailFadeEnd","effectsFadeStart","effectsFadeEnd","qualityGuardDistance","qualityHysteresis"};
                    foreach(var name in names) legacy.Add(new PropertyField(serializedObject.FindProperty(name)));
                    // This panel is added after the Inspector's initial binding.
                    legacy.Bind(serializedObject);
                    shared.Add(legacy);
                }
            }
            OceanInspectorUI.Header(root,"표시 영역");
            OceanInspectorUI.Field(root,serializedObject,"tilesX","가로 타일 수");
            OceanInspectorUI.Field(root,serializedObject,"tilesZ","세로 타일 수");
            OceanInspectorUI.Field(root,serializedObject,"tileSize","타일 크기 (m)");
            root.Add(new HelpBox("평균 파고는 개별 파도의 상한이 아닙니다. 컬링 경계는 파형·접촉·항적 진폭에서 별도로 계산합니다. ",HelpBoxMessageType.Info));
            var placementPanel=new VisualElement();
            root.Add(placementPanel);
            DwtOceanPlacement displayedPlacement=null;
            bool placementInitialized=false;
            void RefreshPlacement()
            {
                var placement=region.GetComponentInParent<DwtOceanPlacement>();
                if(placementInitialized && placement==displayedPlacement) return;
                placementInitialized=true; displayedPlacement=placement;
                placementPanel.Clear();
                OceanInspectorUI.Header(placementPanel,"영역 배치");
                placementPanel.Add(new Label(placement ?
                    (placement.gameObject==region.gameObject ? "이 Ocean의 배치 설정을 사용합니다." : "상위 Ocean의 배치 설정을 따릅니다.") :
                    "고정 배치입니다. Transform으로 위치를 지정합니다."));
                if(placement) OceanInspectorUI.Select(placementPanel,placement,"배치·추종 설정 열기");
            }
            var resources=new Foldout { text="메시·셰이더 리소스",value=false };
            OceanInspectorUI.Field(resources,serializedObject,"tileMesh","고정 격자 / 복구용 TileMesh");
            OceanInspectorUI.Field(resources,serializedObject,"patchMesh","테셀레이션 기본 메시");
            OceanInspectorUI.Field(resources,serializedObject,"tessellationShader","테셀레이션 셰이더");
            resources.Add(new HelpBox("빌드용 인스턴싱 리소스는 공통 Material 내부에서 관리합니다. 수면 외관은 공통 Material에서 편집합니다.",HelpBoxMessageType.Info));
            root.Add(resources);
            var compatibility=new Foldout { text="기존 Scene 호환 참조",value=false };
            OceanInspectorUI.Field(compatibility,serializedObject,"waveSource","이전 수면 어댑터");
            OceanInspectorUI.Field(compatibility,serializedObject,"legacyRendererEnabled","복구 시 기존 Renderer 사용");
            root.Add(compatibility);
            var connection=new Foldout { text="다른 Ocean과 경계 연결 확인",value=false };
            var otherRegion=new ObjectField("상대 Ocean") { objectType=typeof(DwtOceanRegion),allowSceneObjects=true };
            var connectionResult=new HelpBox("완전한 변 접합과 같은 수면 데이터·경계 격자를 확인합니다. 임의 메시를 자동 봉합하지 않습니다.",HelpBoxMessageType.Info);
            connection.Add(otherRegion);
            connection.Add(new Button(()=>
            {
                bool valid=region.ValidateConnection(otherRegion.value as DwtOceanRegion,out var reason);
                connectionResult.messageType=valid ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
                connectionResult.text=reason;
            }) { text="현재 배치의 연결 조건 확인" });
            connection.Add(connectionResult); root.Add(connection);
            var warning=new HelpBox("",HelpBoxMessageType.Warning);
            root.Add(warning);
            var status=new Label { style={ whiteSpace=WhiteSpace.Normal } };
            root.Add(status);
            void Refresh()
            {
                if(!region) return;
                RefreshShared(); RefreshPlacement();
                bool valid=region.ValidateConfiguration(out var reason);
                if(valid && !region.HasValidHeightLimit)
                { valid=false; reason="Material의 평균 파고·컬링 경계 설정이 유효하지 않습니다."; }
                warning.text=valid ? "" : reason;
                warning.style.display=valid ? DisplayStyle.None : DisplayStyle.Flex;
                string camera=region.LastCamera ? region.LastCamera.name : "없음";
                status.text=$"영역 {region.Width:0.##} × {region.Depth:0.##}m / 컬링 높이 ±{region.LastCullHalfHeight:0.##}m\n마지막 카메라: {camera}\n가시 후보 타일 {region.LastVisibleTiles} / 품질 {region.LastHighQualityTiles}·{region.LastMediumQualityTiles}·{region.LastFarQualityTiles} / 제출 {region.LastSubmittedBatches}회";
            }
            Refresh();
            root.TrackSerializedObjectValue(serializedObject,_=>Refresh());
            root.schedule.Execute(Refresh).Every(500);
            return root;
        }
    }

    [CustomEditor(typeof(DwtOceanPlacement))]
    public sealed class DwtOceanPlacementEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            var placement=(DwtOceanPlacement)target;
            OceanInspectorUI.Field(root,serializedObject,"mode","배치 방식");
            var follow=new VisualElement();
            OceanInspectorUI.Field(follow,serializedObject,"waveField","공통 Wave Field");
            OceanInspectorUI.Field(follow,serializedObject,"followTarget","추종 대상");
            OceanInspectorUI.Field(follow,serializedObject,"centerOffset","대상 기준 XZ 오프셋");
            OceanInspectorUI.Field(follow,serializedObject,"snapStep","이동 간격 (m)");
            var grid=new Foldout { text="추종 격자 고급 설정",value=false };
            OceanInspectorUI.Field(grid,serializedObject,"gridOrigin","격자 기준 XZ");
            var capture=new Button(()=>
            {
                serializedObject.Update();
                Vector3 position=placement.transform.position;
                serializedObject.FindProperty("gridOrigin").vector2Value=new Vector2(position.x,position.z);
                serializedObject.ApplyModifiedProperties();
            }) { text="현재 Ocean 위치를 격자 기준으로 사용" };
            grid.Add(capture); follow.Add(grid);
            follow.Add(new HelpBox("추종 모드에서는 매 LateUpdate에 Transform 위치를 덮어씁니다. 자유 배치는 고정 모드를 사용하세요. 표시 영역의 XZ 위치만 격자 간격으로 이동합니다. 파도 좌표·시간과 선박 수면 질의는 이동하지 않습니다. 현재 기본 메시의 4m 간격에 맞춘 설정입니다.",HelpBoxMessageType.Info));
            var snap=new Button(()=>
            {
                Undo.RecordObject(placement.transform,"Snap Ocean display to target");
                placement.SnapToTarget();
            }) { text="현재 대상 위치로 표시 영역 맞추기" };
            follow.Add(snap); root.Add(follow);
            var warning=new HelpBox("",HelpBoxMessageType.Warning);
            root.Add(warning);
            void Refresh()
            {
                if(!placement) return;
                bool following=placement.Mode==DwtOceanPlacement.PlacementMode.FollowTarget;
                follow.style.display=following ? DisplayStyle.Flex : DisplayStyle.None;
                bool valid=placement.ValidateConfiguration(out var reason);
                warning.text=valid ? "" : reason;
                warning.style.display=valid ? DisplayStyle.None : DisplayStyle.Flex;
                snap.SetEnabled(valid && following && !EditorApplication.isPlaying);
                capture.SetEnabled(!EditorApplication.isPlaying);
            }
            root.TrackSerializedObjectValue(serializedObject,_=>Refresh());
            root.schedule.Execute(Refresh).Every(500);
            Refresh(); return root;
        }
    }

    [CustomEditor(typeof(DwtWaveField))]
    public sealed class DwtWaveFieldEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            var field=(DwtWaveField)target;
            OceanInspectorUI.Header(root,"바다 공통 설정");
            OceanInspectorUI.Field(root,serializedObject,"waveMaterial","파도 설정 Material");
            var materialButton=new Button(()=>
            {
                if(!field || !field.WaveMaterial) return;
                Selection.activeObject=field.WaveMaterial;
                EditorGUIUtility.PingObject(field.WaveMaterial);
            }) { text="실제 수면 Material 열기 (높이·색상)" };
            root.Add(materialButton);
            OceanInspectorUI.Field(root,serializedObject,"qualityProfile","공통 품질 프로필");
            OceanInspectorUI.Field(root,serializedObject,"seaLevel","기준 수면 높이");
            OceanInspectorUI.Field(root,serializedObject,"oceanOffset","공통 파도 좌표 오프셋 XZ");
            root.Add(new HelpBox("같은 바다의 Ocean 영역은 이 데이터를 공유합니다. 수면 높이를 바꿀 때는 영역의 Y도 맞추세요. 영역만 숨겨도 공통 시간과 선박 질의는 계속 진행합니다.",HelpBoxMessageType.Info));
            var resource=new Foldout { text="수면 질의 리소스",value=false };
            OceanInspectorUI.Field(resource,serializedObject,"contactShader","높이·기울기 질의 ComputeShader");
            root.Add(resource);
            var status=new Label(); root.Add(status);
            root.schedule.Execute(()=>
            {
                materialButton.SetEnabled(field && field.WaveMaterial);
                if(field) status.text=$"파도 높이 배율 {field.WaveHeightScale:0.###} / 컬링 경계 ±{field.MaxHeight:0.###}m / 시간 {field.ElapsedSeconds:0.00}s / 접촉 파문 {field.ActiveWaves} / 항적 {field.ActiveTrailSegments}";
            }).Every(500);
            return root;
        }
    }
}
