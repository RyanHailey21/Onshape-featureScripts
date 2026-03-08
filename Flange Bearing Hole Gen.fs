FeatureScript 2892;
import(path : "onshape/std/common.fs", version : "2892.0");

/**
 * MF63ZZ Flanged Bearing Press Fit Feature
 *
 * Bearing Specifications (MF63ZZ):
 *   Inner Diameter (ID) : 3.0 mm
 *   Outer Diameter (OD) : 6.0 mm  <- main bore press fit
 *   Flange Diameter     : 7.2 mm  <- flange recess
 *   Total Width         : 2.5 mm
 *   Flange Thickness    : 0.6 mm
 *   Body Depth          : 1.9 mm  (2.5 - 0.6)
 *
 * Usage:
 *   1. Create placeholder holes in your part (any diameter, depth not critical).
 *   2. Apply this feature, selecting the circular top edge(s) of each placeholder hole.
 *   3. The feature replaces each hole with a correct stepped pocket:
 *        - Deep bore    : Dia(OD + press_fit_allowance) x body_depth
 *        - Flange recess: Dia(flange_OD + clearance)   x flange_thickness
 *
 * Press-fit note for FDM 3D printing:
 *   FDM holes typically print 0.1-0.3 mm undersized. The default interference
 *   of -0.1 mm (bore 0.1 mm smaller than bearing OD) is a good FDM starting point.
 */

const BEARING_OD         = 6.0 * millimeter;
const BEARING_FLANGE_OD  = 7.2 * millimeter;
const BEARING_FLANGE_T   = 0.6 * millimeter;
const BEARING_BODY_DEPTH = 1.9 * millimeter;  // total width 2.5 - flange 0.6

export const PRESS_FIT_BOUNDS =
{
    (meter)      : [-3e-4, -1e-4, 3e-4],
    (millimeter) : -0.1,
    (inch)       : -0.004
} as LengthBoundSpec;

export const FLANGE_CLEARANCE_BOUNDS =
{
    (meter)      : [0.0, 2e-4, 1e-3],
    (millimeter) : 0.2,
    (inch)       : 0.008
} as LengthBoundSpec;

export const DEPTH_EXTRA_BOUNDS =
{
    (meter)      : [0.0, 2e-4, 2e-3],
    (millimeter) : 0.2,
    (inch)       : 0.008
} as LengthBoundSpec;


annotation { "Feature Type Name" : "MF63ZZ Bearing Press Fit" }
export const mf63zzBearingPressFit = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        // --- Geometry selection ---
        annotation {
            "Name"             : "Hole edge(s)",
            "Description"      : "Select the circular rim edge of each placeholder hole.",
            "Filter"           : EntityType.EDGE && GeometryType.CIRCLE,
            "MaxNumberOfPicks" : 20
        }
        definition.holeEdges is Query;

        // --- Tolerances ---
        annotation {
            "Name"        : "Press-fit interference",
            "Description" : "Added to bearing OD to set bore diameter. Negative = tighter interference fit. Default -0.1 mm suits most FDM prints."
        }
        isLength(definition.pressFitAllowance, PRESS_FIT_BOUNDS);

        annotation {
            "Name"        : "Flange recess clearance",
            "Description" : "Extra diameter added to flange OD for the recess pocket. 0.2 mm gives a sliding fit."
        }
        isLength(definition.flangeClearance, FLANGE_CLEARANCE_BOUNDS);

        annotation {
            "Name"        : "Extra depth (bottom clearance)",
            "Description" : "Additional depth below bearing body so bearing does not bottom out. 0.2 mm or more recommended for FDM."
        }
        isLength(definition.extraDepth, DEPTH_EXTRA_BOUNDS);
    }
    {
        // Computed pocket dimensions
        const boreDia     = BEARING_OD        + definition.pressFitAllowance;
        const flangeDia   = BEARING_FLANGE_OD + definition.flangeClearance;
        const bodyDepth   = BEARING_BODY_DEPTH + definition.extraDepth;
        const flangeDepth = BEARING_FLANGE_T;

        // Process each selected circular edge independently
        const edgeArray = evaluateQuery(context, definition.holeEdges);

        for (var i = 0; i < size(edgeArray); i += 1)
        {
            const edgeSuffix = toString(i);
            const edge       = edgeArray[i];
            const faceId     = id + ("edge" ~ edgeSuffix);
    
            const circleDef = evCurveDefinition(context, { "edge" : edge, "returnBSplinesAsOther" : true });
            const center    = circleDef.coordSystem.origin;

            const adjFaces    = evaluateQuery(context, qAdjacent(edge, AdjacencyType.EDGE, EntityType.FACE));
            var   entryFace   = adjFaces[0];  // fallback

            for (var f in adjFaces)
            {
                const surfType = evSurfaceDefinition(context, { "face" : f });
                if (surfType.surfaceType == SurfaceType.PLANE)
                {
                    entryFace = f;
                    break;
                }
            }

            const entryPlane = evPlane(context, { "face" : entryFace });

            const faceNormal = entryPlane.normal;


            const sketchPlane = plane(center, faceNormal);


            const targetBody = qOwnerBody(edge);

            const skFlange = newSketchOnPlane(context, faceId + "skFlange", {
                "sketchPlane" : sketchPlane
            });
            skCircle(skFlange, "c", {
                "center" : vector(0, 0) * millimeter,
                "radius" : flangeDia / 2
            });
            skSolve(skFlange);

            const flangeRegion = qNthElement(qSketchRegion(faceId + "skFlange", false), 0);

            opExtrude(context, faceId + "extrudeFlange", {
                "entities"  : flangeRegion,
                "direction" : -faceNormal,
                "endBound"  : BoundingType.BLIND,
                "endDepth"  : flangeDepth
            });

            opDeleteBodies(context, faceId + "delSkFlange", {
                "entities" : qCreatedBy(faceId + "skFlange", EntityType.BODY)
            });


            const skBore = newSketchOnPlane(context, faceId + "skBore", {
                "sketchPlane" : sketchPlane
            });
            skCircle(skBore, "c", {
                "center" : vector(0, 0) * millimeter,
                "radius" : boreDia / 2
            });
            skSolve(skBore);

            const boreRegion = qNthElement(qSketchRegion(faceId + "skBore", false), 0);

            opExtrude(context, faceId + "extrudeBore", {
                "entities"  : boreRegion,
                "direction" : -faceNormal,
                "endBound"  : BoundingType.BLIND,
                "endDepth"  : bodyDepth
            });

            opDeleteBodies(context, faceId + "delSkBore", {
                "entities" : qCreatedBy(faceId + "skBore", EntityType.BODY)
            });

            // --- Single boolean: subtract both tool bodies at once ---
            const allTools = qUnion([
                qCreatedBy(faceId + "extrudeFlange", EntityType.BODY),
                qCreatedBy(faceId + "extrudeBore",   EntityType.BODY)
            ]);

            opBoolean(context, faceId + "boolCut", {
                "tools"         : allTools,
                "targets"       : targetBody,
                "operationType" : BooleanOperationType.SUBTRACTION,
                "keepTools"     : false
            });
        }
    }
);
